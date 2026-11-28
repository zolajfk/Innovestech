using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Examine;
using File = System.IO.File;

namespace Innovestech.Cms.Import;

/// <summary>
/// One-off import of the Umbraco 8 site from content-export.json (made by the v8 ContentExportController).
///
/// - Media and content keep their v8 keys, names and sort order, so pickers, links and URLs stay the same.
/// - Media files are copied from the v8 site to the same /media/... paths under wwwroot.
/// - Safe to re-run: existing items (matched by key) are updated, not duplicated. Re-running overwrites
///   any edits made in v17 to imported items.
/// - Nodes whose document type does not exist in v17 (the dropped v8 types) are skipped with their children.
/// - A report is written to umbraco/Logs/innovestech-import-*.txt; the agreed redirects to
///   umbraco/Logs/innovestech-redirects.json for the React site.
/// </summary>
public class V8Importer(
    IOptions<ImportOptions> options,
    IWebHostEnvironment environment,
    IContentService contentService,
    IMediaService mediaService,
    IContentTypeService contentTypeService,
    ICoreScopeProvider scopeProvider,
    IIndexRebuilder indexRebuilder,
    ILogger<V8Importer> logger)
{
    private const int User = Constants.Security.SuperUserId;

    private readonly ImportLog _log = new();
    private readonly Dictionary<Guid, int> _mediaIds = new();
    private readonly Dictionary<Guid, int> _contentIds = new();
    private readonly HashSet<Guid> _importedContent = new();
    private readonly HashSet<Guid> _importedMedia = new();

    public async Task RunAsync()
    {
        var exportPath = Resolve(options.Value.ExportFile);
        var v8Root = Resolve(options.Value.V8SiteRoot);
        logger.LogInformation("Innovestech import: starting from {ExportFile}", exportPath);
        _log.Info($"Started {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        _log.Info($"Export file: {exportPath}");
        _log.Info($"v8 site folder: {v8Root}");

        if (!File.Exists(exportPath))
        {
            logger.LogError("Innovestech import: export file not found at {ExportFile}", exportPath);
            return;
        }

        var export = JsonNode.Parse(await File.ReadAllTextAsync(exportPath))!.AsObject();
        var converter = new ValueConverter(contentTypeService, _log);
        converter.LoadV8Types(export["documentTypes"]!.AsArray());

        try
        {
            using (var scope = scopeProvider.CreateCoreScope())
            {
                ImportMedia(export["media"]!.AsArray(), v8Root);
                ImportContent(export["content"]!.AsArray(), converter);
                scope.Complete();
            }

            WriteRedirects(export);

            // The Delivery API query index was built before this content existed.
            await indexRebuilder.RebuildIndexAsync(Constants.UmbracoIndexes.DeliveryApiContentIndexName, TimeSpan.FromSeconds(1), true);

            _log.Section("Summary");
            _log.Info($"Media: {_importedMedia.Count}, content: {_importedContent.Count}, macros converted: {converter.MacrosConverted}, warnings: {_log.Warnings}");
            logger.LogInformation("Innovestech import: finished - {Media} media, {Content} content, {Macros} macros, {Warnings} warnings",
                _importedMedia.Count, _importedContent.Count, converter.MacrosConverted, _log.Warnings);
        }
        catch (Exception ex)
        {
            _log.Section("FAILED - nothing was saved to the database");
            _log.Info(ex.ToString());
            logger.LogError(ex, "Innovestech import failed; the database changes were rolled back");
        }
        finally
        {
            WriteReport();
        }
    }

    // ------------------------------------------------------------------ media

    private void ImportMedia(JsonArray media, string v8Root)
    {
        _log.Section("Media");

        // The export lists parents before children.
        foreach (var item in media.OfType<JsonObject>())
        {
            var key = Guid.Parse((string)item["key"]!);
            var name = (string)item["name"]!;
            var typeAlias = (string)item["mediaTypeAlias"]!;
            var parentKey = item["parentKey"] is { } pk ? Guid.Parse((string)pk!) : (Guid?)null;
            var parentId = parentKey.HasValue && _mediaIds.TryGetValue(parentKey.Value, out var pid) ? pid : Constants.System.Root;

            var existing = mediaService.GetById(key);
            var m = existing ?? mediaService.CreateMedia(name, parentId, typeAlias, User);
            if (existing is null) m.Key = key;
            m.Name = name;
            m.SortOrder = (int)item["sortOrder"]!;

            var filePath = (string?)item["filePath"];
            if (!string.IsNullOrEmpty(filePath))
            {
                CopyMediaFile(v8Root, filePath, name);
                var props = item["properties"]?.AsObject();
                // Image cropper JSON ({"src": ...}) and upload paths are stored the same way in v17.
                var umbracoFile = props?["umbracoFile"]?["value"];
                if (umbracoFile is not null) m.SetValue(Constants.Conventions.Media.File, (string)umbracoFile!);
                foreach (var label in new[] { "umbracoWidth", "umbracoHeight", "umbracoBytes", "umbracoExtension" })
                {
                    var v = props?[label]?["value"];
                    if (v is not null && m.HasProperty(label)) m.SetValue(label, v.ToString());
                }

                if (props?["altText"]?["value"] is { } alt && !string.IsNullOrWhiteSpace(alt.ToString()))
                    _log.Warn($"Media '{name}': alt text \"{alt}\" was not imported (the v17 Image type has no alt text field).");
            }

            var result = mediaService.Save(m, User);
            if (!result.Success)
                throw new InvalidOperationException($"Media '{name}' ({key}) could not be saved: {result.Result?.Result}");

            _mediaIds[key] = m.Id;
            _importedMedia.Add(key);
            _log.Info($"{(existing is null ? "created" : "updated")} {typeAlias} '{name}'{(filePath is null ? "" : " " + filePath)}");
        }
    }

    private void CopyMediaFile(string v8Root, string filePath, string name)
    {
        var relative = filePath.Split('?')[0].TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var source = Path.Combine(v8Root, relative);
        var target = Path.Combine(environment.WebRootPath, relative);

        if (!File.Exists(source))
        {
            _log.Warn($"Media '{name}': file not found at {source}");
            return;
        }

        if (File.Exists(target) && new FileInfo(target).Length == new FileInfo(source).Length) return;

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(source, target, overwrite: true);
    }

    // ------------------------------------------------------------------ content

    private void ImportContent(JsonArray roots, ValueConverter converter)
    {
        _log.Section("Content");
        var created = new List<(IContent content, int sortOrder, int parentId)>();

        void Walk(JsonObject node, int parentId)
        {
            var name = (string)node["name"]!;
            var alias = (string)node["contentTypeAlias"]!;
            var url = (string?)node["url"];
            var type = converter.V17Type(alias);
            if (type is null)
            {
                _log.Info($"skipped '{name}' ({alias}, {url}) and its children - type not in Umbraco 17");
                return;
            }

            var key = Guid.Parse((string)node["key"]!);
            var existing = contentService.GetById(key);
            var content = existing ?? contentService.Create(name, parentId, alias, User);
            if (existing is null) content.Key = key;
            content.Name = name;

            SetValues(content, type, node["properties"]?.AsObject(), converter, $"'{name}'");

            var result = contentService.Save(content, User);
            if (!result.Success)
                throw new InvalidOperationException($"Content '{name}' ({key}) could not be saved: {result.Result}");

            _contentIds[key] = content.Id;
            _importedContent.Add(key);
            created.Add((content, (int)node["sortOrder"]!, parentId));
            _log.Info($"{(existing is null ? "created" : "updated")} {alias} '{name}'  (v8 URL {url})");

            foreach (var child in node["children"]?.AsArray().OfType<JsonObject>() ?? [])
                Walk(child, content.Id);
        }

        foreach (var root in roots.OfType<JsonObject>())
            Walk(root, Constants.System.Root);

        // Same order as v8 under every parent (also keeps Home as the first root, which is served at "/").
        foreach (var group in created.GroupBy(c => c.parentId))
            contentService.Sort(group.OrderBy(c => c.sortOrder).Select(c => c.content), User);

        _log.Section("Publishing");
        foreach (var root in created.Where(c => c.parentId == Constants.System.Root).OrderBy(c => c.sortOrder))
        {
            var results = contentService.PublishBranch(root.content, PublishBranchFilter.IncludeUnpublished, ["*"], User).ToList();
            var failed = results.Where(r => !r.Success).ToList();
            foreach (var f in failed)
                _log.Warn($"publish failed for '{f.Content?.Name}': {f.Result}");
            _log.Info($"published '{root.content.Name}' branch: {results.Count - failed.Count} of {results.Count} items");
        }
    }

    private void SetValues(IContent content, IContentType type, JsonObject? v8Properties, ValueConverter converter, string context)
    {
        if (v8Properties is null) return;
        var v17Aliases = type.CompositionPropertyTypes.Select(p => p.Alias).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (alias, prop) in v8Properties)
        {
            var editor = (string?)prop?["editorAlias"] ?? "";
            var raw = prop?["value"];

            if (!v17Aliases.Contains(alias))
            {
                if (HasValue(raw))
                    _log.Warn($"{context}: property '{alias}' has a value but is not in the v17 type - dropped.");
                continue;
            }

            var value = converter.ConvertPropertyValue(editor, raw, $"{context} {alias}");
            content.SetValue(alias, value);
        }
    }

    private static bool HasValue(JsonNode? raw) => raw switch
    {
        null => false,
        JsonValue v when v.TryGetValue<string>(out var s) => !string.IsNullOrWhiteSpace(s) && s != "[]",
        JsonValue v when v.TryGetValue<int>(out var i) => i != 0,
        _ => true,
    };

    // ------------------------------------------------------------------ redirects + report

    /// <summary>
    /// Keeps the v8 redirects whose target page was imported, minus ones that clash with a live URL
    /// or that point into the settings tree. The React site turns this file into 301 redirects.
    /// </summary>
    private void WriteRedirects(JsonObject export)
    {
        _log.Section("Redirects");
        var urlByKey = new Dictionary<Guid, string>();
        void Collect(JsonObject n)
        {
            if (n["url"] is { } u) urlByKey[Guid.Parse((string)n["key"]!)] = (string)u!;
            foreach (var c in n["children"]?.AsArray().OfType<JsonObject>() ?? []) Collect(c);
        }
        foreach (var root in export["content"]!.AsArray().OfType<JsonObject>()) Collect(root);
        var liveUrls = urlByKey.Values.Select(u => u.TrimEnd('/')).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var redirects = new List<object>();
        foreach (var r in export["redirects"]?.AsArray().OfType<JsonObject>() ?? [])
        {
            var contentKey = Guid.Parse((string)r["ContentKey"]!);
            var rawUrl = (string)r["Url"]!;
            // v8 stores "rootId/path"; a leading "/" means a node outside the site root.
            var from = rawUrl.StartsWith('/') ? rawUrl : "/" + rawUrl[(rawUrl.IndexOf('/') + 1)..];

            if (!urlByKey.TryGetValue(contentKey, out var to) || !_importedContent.Contains(contentKey)) continue;
            if (from.StartsWith("/main-navigation", StringComparison.OrdinalIgnoreCase)) continue;
            if (liveUrls.Contains(from.TrimEnd('/')))
            {
                _log.Info($"skipped {from} -> {to}: {from} is a live page");
                continue;
            }

            redirects.Add(new { source = from, destination = to, permanent = true });
            _log.Info($"{from} -> {to}");
        }

        var path = Path.Combine(environment.ContentRootPath, "umbraco", "Logs", "innovestech-redirects.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(redirects, new JsonSerializerOptions { WriteIndented = true }));
        _log.Info($"written to {path}");
    }

    private void WriteReport()
    {
        var path = Path.Combine(environment.ContentRootPath, "umbraco", "Logs", $"innovestech-import-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, _log.ToString());
        logger.LogInformation("Innovestech import: report written to {Path}", path);
    }

    private string Resolve(string path)
        => Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(environment.ContentRootPath, path));
}
