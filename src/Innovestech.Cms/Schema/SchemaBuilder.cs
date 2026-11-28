using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;

namespace Innovestech.Cms.Schema;

public record PropDef(string Alias, string Name, IDataType DataType, string? Description = null, bool Mandatory = false);

public record GroupDef(string Alias, string Name, params PropDef[] Properties);

/// <summary>
/// Small idempotent wrapper around the Umbraco services: creates a data type / content type
/// only when its deterministic key does not exist yet, so restarts never duplicate or overwrite edits.
/// Same approach as the Zola site.
/// </summary>
public class SchemaBuilder(
    IDataTypeService dataTypeService,
    IContentTypeService contentTypeService,
    PropertyEditorCollection propertyEditors,
    IConfigurationEditorJsonSerializer configSerializer,
    IShortStringHelper shortStringHelper,
    ILogger<SchemaBuilder> logger)
{
    private static readonly Guid UserKey = Constants.Security.SuperUserKey;

    public async Task<IDataType> DataTypeAsync(string name, string editorAlias, string editorUiAlias, ValueStorageType storage, Dictionary<string, object>? config = null)
    {
        var key = SchemaKeys.DataType(name);
        var existing = await dataTypeService.GetAsync(key);
        if (existing is not null) return existing;

        if (!propertyEditors.TryGet(editorAlias, out var editor))
            throw new InvalidOperationException($"Property editor '{editorAlias}' not found.");

        var dataType = new DataType(editor, configSerializer)
        {
            Key = key,
            Name = name,
            EditorUiAlias = editorUiAlias,
            DatabaseType = storage,
            ConfigurationData = config ?? new Dictionary<string, object>(),
        };

        var result = await dataTypeService.CreateAsync(dataType, UserKey);
        if (!result.Success) throw new InvalidOperationException($"Data type '{name}' failed: {result.Status}");
        logger.LogInformation("Innovestech schema: created data type {Name}", name);
        return result.Result!;
    }

    public async Task<IDataType> BuiltInAsync(Guid key)
        => await dataTypeService.GetAsync(key) ?? throw new InvalidOperationException($"Built-in data type {key} missing.");

    public async Task<IContentType> ContentTypeAsync(
        string alias, string name, string icon,
        bool isElement = false, bool allowedAsRoot = false,
        string? description = null,
        string[]? compositions = null,
        params GroupDef[] groups)
    {
        var key = SchemaKeys.ContentType(alias);
        var existing = contentTypeService.Get(key);
        if (existing is not null) return existing;

        var contentType = new ContentType(shortStringHelper, -1)
        {
            Key = key,
            Alias = alias,
            Name = name,
            Icon = icon,
            Description = description,
            IsElement = isElement,
            AllowedAsRoot = allowedAsRoot,
        };

        foreach (var compositionAlias in compositions ?? [])
        {
            var composition = contentTypeService.Get(compositionAlias)
                ?? throw new InvalidOperationException($"Composition '{compositionAlias}' missing.");
            contentType.AddContentType(composition);
        }

        var sort = 0;
        foreach (var group in groups)
        {
            contentType.AddPropertyGroup(group.Alias, group.Name);
            foreach (var p in group.Properties)
            {
                var propertyType = new PropertyType(shortStringHelper, p.DataType, p.Alias)
                {
                    Name = p.Name,
                    Description = p.Description,
                    Mandatory = p.Mandatory,
                    SortOrder = sort++,
                };
                contentType.AddPropertyType(propertyType, group.Alias, group.Name);
            }
        }

        await contentTypeService.SaveAsync(contentType, UserKey);
        logger.LogInformation("Innovestech schema: created content type {Alias}", alias);
        return contentType;
    }

    /// <summary>Sets allowed children only when none have been configured yet (never overrides editor changes).</summary>
    public async Task AllowChildrenAsync(string parentAlias, params string[] childAliases)
    {
        var parent = contentTypeService.Get(parentAlias)!;
        if (parent.AllowedContentTypes?.Any() == true) return;
        parent.AllowedContentTypes = childAliases
            .Select((alias, i) => new ContentTypeSort(SchemaKeys.ContentType(alias), i, alias))
            .ToArray();
        await contentTypeService.SaveAsync(parent, UserKey);
    }
}
