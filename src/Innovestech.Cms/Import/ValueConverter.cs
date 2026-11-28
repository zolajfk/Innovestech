using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Innovestech.Cms.Schema;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Innovestech.Cms.Import;

/// <summary>
/// Converts raw Umbraco 8 stored values into Umbraco 17 stored values.
///
/// Most editors store the same format in both versions (text, dropdown JSON arrays, media picker JSON,
/// tree picker UDIs), so those pass through. The differences handled here are:
///  - Block List: v8 { layout: [{contentUdi}], contentData: [{contentTypeKey, udi, prop: value}] }
///                v17 { layout: [{contentKey}], contentData: [{contentTypeKey, key, values: [...]}], expose: [...] }
///  - Rich text: TinyMCE HTML becomes the v17 { markup, blocks } value, and the InsertIcon / InsertButton
///    macros become iconBlock / buttonBlock rich text blocks.
///  - True/false: stored as 0/1.
/// </summary>
public partial class ValueConverter(IContentTypeService contentTypeService, ImportLog log)
{
    [GeneratedRegex(@"<p>\s*(<\?UMBRACO_MACRO\s+.*?/>)\s*</p>|<\?UMBRACO_MACRO\s+.*?/>", RegexOptions.Singleline)]
    private static partial Regex MacroRegex();

    [GeneratedRegex(@"(?<name>\w+)\s*=\s*""(?<value>[^""]*)""")]
    private static partial Regex MacroAttrRegex();

    private static readonly HashSet<string> IconSizes = ["1x", "2x", "3x", "4x", "5x"];
    private static readonly HashSet<string> ButtonColours = ["white", "darkblue", "earthgold", "mossgreen"];

    /// <summary>v8 element type key -> v8 alias, and v8 alias -> (property alias -> v8 editor alias).</summary>
    private readonly Dictionary<Guid, string> _v8ElementAliases = new();
    private readonly Dictionary<string, Dictionary<string, string>> _v8Editors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IContentType?> _v17Types = new(StringComparer.OrdinalIgnoreCase);

    public int MacrosConverted { get; private set; }

    /// <summary>Loads the v8 document type definitions from the export (needed to read Block List data).</summary>
    public void LoadV8Types(JsonArray documentTypes)
    {
        foreach (var t in documentTypes.OfType<JsonObject>())
        {
            var alias = (string)t["Alias"]!;
            _v8ElementAliases[Guid.Parse((string)t["Key"]!)] = alias;

            var editors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var groups = t["groups"]?.AsArray() ?? [];
            var props = groups.SelectMany(g => g!["properties"]!.AsArray())
                .Concat(t["ungroupedProperties"]?.AsArray() ?? []);
            foreach (var p in props.OfType<JsonObject>())
                editors[(string)p["Alias"]!] = (string)p["PropertyEditorAlias"]!;
            _v8Editors[alias] = editors;
        }
    }

    public IContentType? V17Type(string alias)
    {
        if (!_v17Types.TryGetValue(alias, out var type))
            _v17Types[alias] = type = contentTypeService.Get(alias);
        return type;
    }

    // ------------------------------------------------------------------ top-level values

    /// <summary>Converts a page property for IContent.SetValue. Returns null when there is nothing to set.</summary>
    public object? ConvertPropertyValue(string v8EditorAlias, JsonNode? v8Value, string context)
    {
        if (IsEmpty(v8Value)) return null;

        switch (v8EditorAlias)
        {
            case "Umbraco.TinyMCE":
                return RichTextValue(AsString(v8Value), context).ToJsonString();
            case "Umbraco.BlockList":
                return BlockList(AsString(v8Value), context);
            case "Umbraco.TrueFalse":
                return ToBool(v8Value) ? 1 : 0;
            case "Umbraco.DropDown.Flexible":
                return DropdownValue(AsString(v8Value));
            default:
                // TextBox, TextArea, MediaPicker3, MultiNodeTreePicker: identical storage format
                return AsString(v8Value);
        }
    }

    // ------------------------------------------------------------------ block list

    private string? BlockList(string v8Json, string context)
    {
        var v8 = JsonNode.Parse(v8Json)!.AsObject();
        var contentByUdi = (v8["contentData"]?.AsArray() ?? [])
            .OfType<JsonObject>()
            .ToDictionary(c => (string)c["udi"]!, StringComparer.OrdinalIgnoreCase);

        if (v8["settingsData"]?.AsArray().Count > 0)
            log.Warn($"{context}: block settings data was ignored (none of the v8 blocks use settings).");

        var layout = new JsonArray();
        var contentData = new JsonArray();
        var expose = new JsonArray();

        var v8Layout = v8["layout"]?["Umbraco.BlockList"]?.AsArray() ?? [];
        var index = 0;
        foreach (var item in v8Layout.OfType<JsonObject>())
        {
            var udi = (string)item["contentUdi"]!;
            if (!contentByUdi.TryGetValue(udi, out var data))
            {
                log.Warn($"{context}: block {udi} is in the layout but has no content - skipped.");
                continue;
            }

            var block = Block(data, $"{context} > block {index++}");
            if (block is null) continue;

            var key = block["key"]!.GetValue<Guid>();
            contentData.Add(block);
            layout.Add(new JsonObject { ["contentKey"] = key });
            expose.Add(new JsonObject { ["contentKey"] = key, ["culture"] = null, ["segment"] = null });
        }

        if (contentData.Count == 0) return null;

        return new JsonObject
        {
            ["layout"] = new JsonObject { ["Umbraco.BlockList"] = layout },
            ["contentData"] = contentData,
            ["settingsData"] = new JsonArray(),
            ["expose"] = expose,
        }.ToJsonString();
    }

    private JsonObject? Block(JsonObject v8Data, string context)
    {
        var v8TypeKey = Guid.Parse((string)v8Data["contentTypeKey"]!);
        if (!_v8ElementAliases.TryGetValue(v8TypeKey, out var alias))
        {
            log.Warn($"{context}: unknown v8 element type {v8TypeKey} - skipped.");
            return null;
        }

        var v17Type = V17Type(alias);
        if (v17Type is null)
        {
            log.Warn($"{context}: block type '{alias}' is not in Umbraco 17 - skipped.");
            return null;
        }

        // Keep the v8 block key, so re-running the import produces the same blocks.
        var key = UdiToGuid((string)v8Data["udi"]!);
        var v8Editors = _v8Editors.GetValueOrDefault(alias) ?? new Dictionary<string, string>();
        var v17Properties = v17Type.CompositionPropertyTypes.ToDictionary(p => p.Alias, StringComparer.OrdinalIgnoreCase);

        var values = new JsonArray();
        foreach (var (propAlias, v8Value) in v8Data)
        {
            if (propAlias is "contentTypeKey" or "udi" || IsEmpty(v8Value)) continue;

            if (!v17Properties.TryGetValue(propAlias, out var v17Prop))
            {
                log.Warn($"{context} ({alias}): property '{propAlias}' has a value but no v17 property - dropped.");
                continue;
            }

            var v8Editor = v8Editors.GetValueOrDefault(propAlias) ?? "";
            var value = BlockValue(v8Editor, v8Value, $"{context} ({alias}.{propAlias})");
            if (value is null) continue;

            values.Add(BlockPropertyValue(v17Prop.PropertyEditorAlias, v17Prop.Alias, value));
        }

        return new JsonObject
        {
            ["contentTypeKey"] = v17Type.Key,
            ["key"] = key,
            ["values"] = values,
        };
    }

    /// <summary>A value inside block data: rich text is an object, everything else keeps its v8 (string) form.</summary>
    private JsonNode? BlockValue(string v8EditorAlias, JsonNode? v8Value, string context) => v8EditorAlias switch
    {
        "Umbraco.TinyMCE" => RichTextValue(AsString(v8Value), context),
        "Umbraco.TrueFalse" => JsonValue.Create(ToBool(v8Value) ? 1 : 0),
        "Umbraco.DropDown.Flexible" => JsonValue.Create(DropdownValue(AsString(v8Value))),
        "Umbraco.BlockList" => BlockList(AsString(v8Value), context) is { } nested ? JsonNode.Parse(nested) : null,
        _ => JsonValue.Create(AsString(v8Value)),
    };

    private static JsonObject BlockPropertyValue(string editorAlias, string alias, JsonNode value) => new()
    {
        ["editorAlias"] = editorAlias,
        ["culture"] = null,
        ["segment"] = null,
        ["alias"] = alias,
        ["value"] = value,
    };

    // ------------------------------------------------------------------ rich text + macros

    /// <summary>Builds a v17 rich text value { markup, blocks }, turning macros into rich text blocks.</summary>
    public JsonObject RichTextValue(string html, string context)
    {
        var contentData = new JsonArray();
        var layout = new JsonArray();
        var expose = new JsonArray();
        var index = 0;

        var markup = MacroRegex().Replace(html, match =>
        {
            var macroMarkup = match.Groups[1].Success ? match.Groups[1].Value : match.Value;
            var attrs = MacroAttrRegex().Matches(macroMarkup)
                .ToDictionary(m => m.Groups["name"].Value, m => m.Groups["value"].Value, StringComparer.OrdinalIgnoreCase);
            attrs.TryGetValue("macroAlias", out var macroAlias);

            // Deterministic key: re-running the import gives the same block keys.
            var key = SchemaKeys.For("rteblock", $"{context}#{index++}");
            var block = macroAlias switch
            {
                "InsertIcon" => IconBlock(key, attrs, context),
                "InsertButton" => ButtonBlock(key, attrs, context),
                _ => null,
            };

            if (block is null)
            {
                log.Warn($"{context}: macro '{macroAlias}' was not converted and has been left in the text: {macroMarkup}");
                return match.Value;
            }

            MacrosConverted++;
            contentData.Add(block);
            layout.Add(new JsonObject { ["contentKey"] = key });
            expose.Add(new JsonObject { ["contentKey"] = key, ["culture"] = null, ["segment"] = null });
            var blockAlias = macroAlias == "InsertIcon" ? "iconBlock" : "buttonBlock";
            log.Info($"{context}: {macroAlias} -> {blockAlias} ({string.Join(", ", attrs.Where(a => a.Key != "macroAlias").Select(a => $"{a.Key}={a.Value}"))})");
            return $"<umb-rte-block data-content-key=\"{key}\"><!--Umbraco-Block--></umb-rte-block>";
        });

        return new JsonObject
        {
            ["markup"] = markup,
            ["blocks"] = contentData.Count == 0
                ? null
                : new JsonObject
                {
                    ["layout"] = new JsonObject { ["Umbraco.RichText"] = layout },
                    ["contentData"] = contentData,
                    ["settingsData"] = new JsonArray(),
                    ["expose"] = expose,
                },
        };
    }

    private JsonObject? IconBlock(Guid key, Dictionary<string, string> attrs, string context)
    {
        var type = V17Type("iconBlock");
        if (type is null || !attrs.TryGetValue("iconText", out var iconText) || string.IsNullOrWhiteSpace(iconText))
            return null;

        var values = new JsonArray { BlockPropertyValue(EditorOf(type, "iconClass"), "iconClass", JsonValue.Create(iconText.Trim().ToLowerInvariant())!) };

        if (attrs.TryGetValue("iconSize", out var size) && !string.IsNullOrWhiteSpace(size))
        {
            size = size.Trim().ToLowerInvariant();
            if (IconSizes.Contains(size))
                values.Add(BlockPropertyValue(EditorOf(type, "iconSize"), "iconSize", JsonValue.Create(Dropdown(size))!));
            else
                log.Warn($"{context}: icon size '{size}' is not one of {string.Join("/", IconSizes)} - left empty.");
        }

        return new JsonObject { ["contentTypeKey"] = type.Key, ["key"] = key, ["values"] = values };
    }

    private JsonObject? ButtonBlock(Guid key, Dictionary<string, string> attrs, string context)
    {
        var type = V17Type("buttonBlock");
        if (type is null) return null;

        attrs.TryGetValue("buttonText", out var text);
        attrs.TryGetValue("buttonLink", out var link);
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(link))
        {
            log.Warn($"{context}: InsertButton without text or link.");
            return null;
        }

        var values = new JsonArray
        {
            BlockPropertyValue(EditorOf(type, "buttonText"), "buttonText", JsonValue.Create(text)!),
            // Content keys are kept from v8, so the umb://document UDI still points to the right page.
            BlockPropertyValue(EditorOf(type, "buttonLink"), "buttonLink", JsonValue.Create(link.Trim())!),
            BlockPropertyValue(EditorOf(type, "showArrow"), "showArrow", JsonValue.Create(attrs.TryGetValue("showArrow", out var arrow) && arrow.Trim() != "0" ? 1 : 0)!),
        };

        if (attrs.TryGetValue("buttonColour", out var colour) && !string.IsNullOrWhiteSpace(colour))
        {
            colour = colour.Trim().ToLowerInvariant();
            if (ButtonColours.Contains(colour))
                values.Add(BlockPropertyValue(EditorOf(type, "buttonColour"), "buttonColour", JsonValue.Create(Dropdown(colour))!));
            else
                log.Warn($"{context}: button colour '{colour}' is not one of {string.Join("/", ButtonColours)} - left as default (white).");
        }

        return new JsonObject { ["contentTypeKey"] = type.Key, ["key"] = key, ["values"] = values };
    }

    private static string EditorOf(IContentType type, string alias)
        => type.CompositionPropertyTypes.First(p => p.Alias == alias).PropertyEditorAlias;

    // ------------------------------------------------------------------ helpers

    private static string Dropdown(string value) => JsonSerializer.Serialize(new[] { value });

    /// <summary>v8 and v17 both store dropdowns as a JSON array string; wrap a bare value just in case.</summary>
    private static string DropdownValue(string raw)
        => raw.TrimStart().StartsWith('[') ? raw : Dropdown(raw);

    private static bool IsEmpty(JsonNode? value) => value switch
    {
        null => true,
        JsonValue v when v.TryGetValue<string>(out var s) => string.IsNullOrWhiteSpace(s) || s == "[]",
        _ => false,
    };

    private static string AsString(JsonNode? value) => value switch
    {
        null => "",
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        _ => value.ToJsonString(),
    };

    private static bool ToBool(JsonNode? value) => AsString(value).Trim().ToLowerInvariant() is "1" or "true";

    public static Guid UdiToGuid(string udi) => Guid.ParseExact(udi[(udi.LastIndexOf('/') + 1)..], "N");
}
