using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using File = System.IO.File;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Hosting;
using System.Web.Http;
using Umbraco.Core.Models;
using Umbraco.Core.Models.PublishedContent;
using Umbraco.Web;
using Umbraco.Web.WebApi;

namespace Innovestech_Umbraco.Controller
{
    /// <summary>
    /// TEMPORARY - one-off export of the published site for the Umbraco 17 migration.
    /// Remove once the migration is complete.
    ///
    /// Usage: log in to the Umbraco backoffice on a LOCAL copy of the site, then open
    ///   /umbraco/backoffice/api/ContentExport/Export
    /// The JSON is returned and also written to ~/App_Data/Export/content-export.json.
    ///
    /// Exports the published (current) version of every content and media item with raw stored
    /// property values (Block List JSON, rich text with macros, picker UDIs), plus document/media/data
    /// type definitions, templates, domains, redirects, dictionary items, a macro inventory and a
    /// check that every media file exists on disk.
    /// </summary>
    public class ContentExportController : UmbracoAuthorizedApiController
    {
        private static readonly Regex MacroRegex =
            new Regex(@"<\?UMBRACO_MACRO\s+(?<attrs>.*?)\s*/>", RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex MacroAttrRegex =
            new Regex(@"(?<name>[\w]+)\s*=\s*""(?<value>[^""]*)""", RegexOptions.Compiled);

        [HttpGet]
        public HttpResponseMessage Export()
        {
            if (!Request.IsLocal())
            {
                return Request.CreateResponse(HttpStatusCode.Forbidden, "Content export is only available on a local request.");
            }

            var macros = new List<object>();
            var warnings = new List<string>();

            var content = Umbraco.ContentAtRoot()
                .OrderBy(x => x.SortOrder)
                .Select(x => ExportNode(x, null, macros, warnings))
                .ToList();

            var media = new List<object>();
            var missingMediaFiles = new List<object>();
            foreach (var root in Umbraco.MediaAtRoot().OrderBy(x => x.SortOrder))
            {
                ExportMedia(root, null, media, missingMediaFiles, warnings);
            }

            var export = new
            {
                exportedUtc = DateTime.UtcNow,
                umbracoVersion = global::Umbraco.Core.Configuration.UmbracoVersion.SemanticVersion.ToString(),
                summary = new
                {
                    contentNodes = CountNodes(content),
                    mediaItems = media.Count,
                    missingMediaFiles = missingMediaFiles.Count,
                    macroUsages = macros.Count,
                    warnings = warnings.Count
                },
                warnings,
                macros,
                missingMediaFiles,
                content,
                media,
                documentTypes = ExportDocumentTypes(),
                mediaTypes = ExportMediaTypes(),
                dataTypes = ExportDataTypes(warnings),
                templates = Services.FileService.GetTemplates()
                    .Select(t => new { t.Id, t.Key, t.Alias, t.Name, masterTemplateAlias = t.MasterTemplateAlias })
                    .ToList(),
                domains = Services.DomainService.GetAll(true)
                    .Select(d => new { d.DomainName, d.RootContentId, d.LanguageIsoCode, d.IsWildcard })
                    .ToList(),
                redirects = ExportRedirects(),
                dictionary = ExportDictionary()
            };

            var json = JsonConvert.SerializeObject(export, Formatting.Indented);

            var folder = HostingEnvironment.MapPath("~/App_Data/Export");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "content-export.json"), json, Encoding.UTF8);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }

        // ---------------------------------------------------------------- content

        private object ExportNode(IPublishedContent node, Guid? parentKey, List<object> macros, List<string> warnings)
        {
            var template = node.TemplateId.HasValue && node.TemplateId.Value > 0
                ? Services.FileService.GetTemplate(node.TemplateId.Value)
                : null;

            var properties = ExportProperties(node, macros, warnings);

            return new
            {
                id = node.Id,
                key = node.Key,
                parentKey,
                name = node.Name,
                urlSegment = node.UrlSegment,
                url = SafeUrl(node, warnings),
                level = node.Level,
                sortOrder = node.SortOrder,
                contentTypeAlias = node.ContentType.Alias,
                templateAlias = template?.Alias,
                createDate = node.CreateDate,
                updateDate = node.UpdateDate,
                properties,
                // Single-culture site, so all-cultures children are the published children
                children = node.ChildrenForAllCultures
                    .OrderBy(x => x.SortOrder)
                    .Select(x => ExportNode(x, node.Key, macros, warnings))
                    .ToList()
            };
        }

        private Dictionary<string, object> ExportProperties(IPublishedContent node, List<object> macros, List<string> warnings)
        {
            var result = new Dictionary<string, object>();

            foreach (var property in node.Properties)
            {
                object raw;
                try
                {
                    raw = property.GetSourceValue();
                }
                catch (Exception ex)
                {
                    warnings.Add($"{node.Name} ({node.Key}) property '{property.Alias}': could not read source value - {ex.Message}");
                    continue;
                }

                var editorAlias = property.PropertyType.EditorAlias;
                result[property.Alias] = new { editorAlias, value = raw };

                if (raw is string s && s.IndexOf("UMBRACO_MACRO", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    FindMacros(s, node, property.Alias, editorAlias, macros);
                }
            }

            return result;
        }

        private static string SafeUrl(IPublishedContent node, List<string> warnings)
        {
            try
            {
                return node.Url(mode: UrlMode.Relative);
            }
            catch (Exception ex)
            {
                warnings.Add($"{node.Name} ({node.Key}): could not resolve URL - {ex.Message}");
                return null;
            }
        }

        private static int CountNodes(IEnumerable<object> nodes)
        {
            var count = 0;
            foreach (dynamic n in nodes)
            {
                count += 1 + CountNodes((IEnumerable<object>)n.children);
            }
            return count;
        }

        // ---------------------------------------------------------------- macros

        /// <summary>
        /// Finds macros in a raw value. Block List values are JSON, so their rich text is JSON-escaped;
        /// parse them and search every string inside instead of the raw text.
        /// </summary>
        private static void FindMacros(string raw, IPublishedContent node, string propertyAlias, string editorAlias, List<object> macros)
        {
            var trimmed = raw.TrimStart();
            if (trimmed.StartsWith("{") || trimmed.StartsWith("["))
            {
                try
                {
                    var token = JToken.Parse(raw);
                    foreach (var value in token.SelectTokens("$..*").OfType<JValue>().Where(v => v.Type == JTokenType.String))
                    {
                        var path = value.Path;
                        AddMacros((string)value.Value, node, propertyAlias, editorAlias, path, macros);
                    }
                    return;
                }
                catch (JsonException)
                {
                    // Not JSON after all - fall through and treat it as text
                }
            }

            AddMacros(raw, node, propertyAlias, editorAlias, null, macros);
        }

        private static void AddMacros(string text, IPublishedContent node, string propertyAlias, string editorAlias, string jsonPath, List<object> macros)
        {
            foreach (Match match in MacroRegex.Matches(text))
            {
                var parameters = MacroAttrRegex.Matches(match.Groups["attrs"].Value)
                    .Cast<Match>()
                    .ToDictionary(m => m.Groups["name"].Value, m => m.Groups["value"].Value, StringComparer.OrdinalIgnoreCase);

                parameters.TryGetValue("macroAlias", out var macroAlias);
                parameters.Remove("macroAlias");

                macros.Add(new
                {
                    nodeKey = node.Key,
                    nodeName = node.Name,
                    propertyAlias,
                    editorAlias,
                    jsonPath,
                    macroAlias,
                    parameters,
                    markup = match.Value
                });
            }
        }

        // ---------------------------------------------------------------- media

        private void ExportMedia(IPublishedContent item, Guid? parentKey, List<object> media, List<object> missing, List<string> warnings)
        {
            var properties = new Dictionary<string, object>();
            foreach (var property in item.Properties)
            {
                try
                {
                    properties[property.Alias] = new { editorAlias = property.PropertyType.EditorAlias, value = property.GetSourceValue() };
                }
                catch (Exception ex)
                {
                    warnings.Add($"Media {item.Name} ({item.Key}) property '{property.Alias}': {ex.Message}");
                }
            }

            var filePath = GetMediaFilePath(item);
            bool? fileExists = null;
            if (!string.IsNullOrEmpty(filePath))
            {
                var physical = HostingEnvironment.MapPath("~" + filePath.Split('?')[0]);
                fileExists = physical != null && File.Exists(physical);
                if (fileExists == false)
                {
                    missing.Add(new { key = item.Key, name = item.Name, filePath });
                }
            }

            media.Add(new
            {
                id = item.Id,
                key = item.Key,
                parentKey,
                name = item.Name,
                level = item.Level,
                sortOrder = item.SortOrder,
                mediaTypeAlias = item.ContentType.Alias,
                filePath,
                fileExists,
                createDate = item.CreateDate,
                updateDate = item.UpdateDate,
                properties
            });

            foreach (var child in item.ChildrenForAllCultures.OrderBy(x => x.SortOrder))
            {
                ExportMedia(child, item.Key, media, missing, warnings);
            }
        }

        /// <summary>umbracoFile is an image cropper JSON value ({"src": ...}) for images, or a plain path for files.</summary>
        private static string GetMediaFilePath(IPublishedContent item)
        {
            var raw = item.GetProperty("umbracoFile")?.GetSourceValue() as string;
            if (string.IsNullOrWhiteSpace(raw))
                return null;

            raw = raw.Trim();
            if (raw.StartsWith("{"))
            {
                try
                {
                    return JObject.Parse(raw).Value<string>("src");
                }
                catch (JsonException)
                {
                    return null;
                }
            }

            return raw;
        }

        // ---------------------------------------------------------------- types

        private object ExportDocumentTypes()
        {
            return Services.ContentTypeService.GetAll()
                .OrderBy(t => t.Alias)
                .Select(t => new
                {
                    t.Id,
                    t.Key,
                    t.Alias,
                    t.Name,
                    t.Description,
                    t.Icon,
                    t.IsElement,
                    t.AllowedAsRoot,
                    t.IsContainer,
                    parentId = t.ParentId,
                    compositions = t.ContentTypeComposition.Select(c => c.Alias).ToList(),
                    allowedChildren = t.AllowedContentTypes?.Select(a => a.Alias).ToList(),
                    allowedTemplates = t.AllowedTemplates?.Select(a => a.Alias).ToList(),
                    defaultTemplate = t.DefaultTemplate?.Alias,
                    groups = ExportGroups(t),
                    ungroupedProperties = t.NoGroupPropertyTypes.Select(ExportPropertyType).ToList()
                })
                .ToList();
        }

        private object ExportMediaTypes()
        {
            return Services.MediaTypeService.GetAll()
                .OrderBy(t => t.Alias)
                .Select(t => new
                {
                    t.Id,
                    t.Key,
                    t.Alias,
                    t.Name,
                    t.Icon,
                    t.AllowedAsRoot,
                    compositions = t.ContentTypeComposition.Select(c => c.Alias).ToList(),
                    allowedChildren = t.AllowedContentTypes?.Select(a => a.Alias).ToList(),
                    groups = ExportGroups(t),
                    ungroupedProperties = t.NoGroupPropertyTypes.Select(ExportPropertyType).ToList()
                })
                .ToList();
        }

        /// <summary>Only the type's own groups and properties - inherited ones are listed under the composition.</summary>
        private static object ExportGroups(IContentTypeBase type)
        {
            return type.PropertyGroups
                .OrderBy(g => g.SortOrder)
                .Select(g => new
                {
                    g.Key,
                    g.Name,
                    g.SortOrder,
                    properties = g.PropertyTypes.OrderBy(p => p.SortOrder).Select(ExportPropertyType).ToList()
                })
                .ToList();
        }

        private static object ExportPropertyType(PropertyType p)
        {
            return new
            {
                p.Key,
                p.Alias,
                p.Name,
                p.Description,
                p.Mandatory,
                p.SortOrder,
                p.ValidationRegExp,
                p.DataTypeId,
                p.DataTypeKey,
                p.PropertyEditorAlias
            };
        }

        private object ExportDataTypes(List<string> warnings)
        {
            var result = new List<object>();
            foreach (var d in Services.DataTypeService.GetAll().OrderBy(d => d.Name))
            {
                JToken configuration = null;
                try
                {
                    configuration = d.Configuration == null ? null : JToken.FromObject(d.Configuration);
                }
                catch (Exception ex)
                {
                    warnings.Add($"Data type '{d.Name}': could not serialise configuration - {ex.Message}");
                }

                result.Add(new
                {
                    d.Id,
                    d.Key,
                    d.Name,
                    d.EditorAlias,
                    databaseType = d.DatabaseType.ToString(),
                    configuration
                });
            }
            return result;
        }

        // ---------------------------------------------------------------- other

        private object ExportRedirects()
        {
            var redirects = Services.RedirectUrlService.GetAllRedirectUrls(0, 10000, out long _);
            return redirects
                .Select(r => new { r.Url, r.ContentKey, r.ContentId, r.Culture, r.CreateDateUtc })
                .ToList();
        }

        private object ExportDictionary()
        {
            var localization = Services.LocalizationService;
            return localization.GetDictionaryItemDescendants(null)
                .Select(item => new
                {
                    item.Key,
                    item.ItemKey,
                    item.ParentId,
                    translations = item.Translations.Select(t => new
                    {
                        language = t.Language?.IsoCode ?? localization.GetLanguageById(t.LanguageId)?.IsoCode,
                        t.Value
                    }).ToList()
                })
                .ToList();
        }
    }
}
