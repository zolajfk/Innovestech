using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Innovestech.Cms.Schema;

/// <summary>
/// The Innovestech content model in Umbraco 17. It keeps the Umbraco 8 aliases (so the content importer can
/// copy values across almost directly) but only the types and properties the v8 site actually uses.
///
/// Dropped from v8: CCD*, applicationForm, monitoringForm, applicationFormPrint, blogCategories, blogCategory,
/// trusteeBlock, captionedImageBlock, sliderBlock, and the unused master fields (useImageCycler, alertText,
/// hidePublishedDate, umbracoUrlAlias) and standardPage.bodyText.
/// New: iconBlock and buttonBlock, which replace the InsertIcon / InsertButton macros inside rich text.
/// </summary>
public class InnovestechSchema(SchemaBuilder b, IMediaTypeService mediaTypeService)
{
    // Built-in Umbraco data types (fixed keys in every install)
    private static readonly Guid TextstringKey = Guid.Parse("0cc0eba1-9960-42c9-bf9b-60e150b429ae");
    private static readonly Guid TextareaKey = Guid.Parse("c6bac0dd-4ab9-45b1-8e30-e4b619ee5da3");
    private static readonly Guid TrueFalseKey = Guid.Parse("92897bc6-a5f3-4ffe-ae27-f2e7e33dda49");

    private static string Key(string contentTypeAlias) => SchemaKeys.ContentType(contentTypeAlias).ToString();

    public async Task CreateAsync()
    {
        // ---------- Built-in ----------
        var text = await b.BuiltInAsync(TextstringKey);
        var textarea = await b.BuiltInAsync(TextareaKey);
        var toggle = await b.BuiltInAsync(TrueFalseKey);

        var imageType = mediaTypeService.Get(Constants.Conventions.MediaTypes.Image)!.Key;

        // ---------- Dropdowns (same values as v8, so stored values import unchanged) ----------
        Task<IDataType> Dropdown(string name, params string[] items) => b.DataTypeAsync(name,
            Constants.PropertyEditors.Aliases.DropDownListFlexible, "Umb.PropertyEditorUi.Dropdown", ValueStorageType.Nvarchar,
            new() { ["multiple"] = false, ["items"] = items });

        var style = await Dropdown("Innovestech – Style", "White", "Forest Green", "Earth Gold", "Moss Green", "Grey");
        var blockWidth = await Dropdown("Innovestech – Block Width", "25%", "33%", "50%", "66%", "75%");
        var alignContent = await Dropdown("Innovestech – Align Content", "Left", "Center", "Right");
        var flexDirection = await Dropdown("Innovestech – Flex Direction", "Row", "Column");
        var imageCrop = await Dropdown("Innovestech – Image Crop", "Small", "Medium", "Large", "Square");
        var padding = await Dropdown("Innovestech – Padding", "4px", "8px", "16px", "24px", "48px");
        var subStyle = await Dropdown("Innovestech – Text Sub Style", "None", "Shadow Box", "Gold Edge", "Ticks");
        var iconSize = await Dropdown("Innovestech – Icon Size", "1x", "2x", "3x", "4x", "5x");
        // Values match the v8 InsertButton macro's buttonColour parameter
        var buttonColour = await Dropdown("Innovestech – Button Colour", "white", "darkblue", "earthgold", "mossgreen");

        // ---------- Pickers ----------
        var image = await b.DataTypeAsync("Innovestech – Image Picker", Constants.PropertyEditors.Aliases.MediaPicker3, "Umb.PropertyEditorUi.MediaPicker", ValueStorageType.Ntext, new()
        {
            ["filter"] = imageType.ToString(),
            ["multiple"] = false,
            ["enableLocalFocalPoint"] = true,
            ["validationLimit"] = new Dictionary<string, object> { ["min"] = 0, ["max"] = 1 },
            ["crops"] = new[] { new Dictionary<string, object> { ["alias"] = "medium", ["label"] = "Medium", ["width"] = 900, ["height"] = 350 } },
        });

        Task<IDataType> PagePicker(string name, int max) => b.DataTypeAsync(name,
            Constants.PropertyEditors.Aliases.MultiNodeTreePicker, "Umb.PropertyEditorUi.ContentPicker", ValueStorageType.Ntext, new()
            {
                ["startNode"] = new Dictionary<string, object> { ["type"] = "content" },
                ["minNumber"] = 0,
                ["maxNumber"] = max,
            });

        var pagePicker = await PagePicker("Innovestech – Page Picker", 1);
        var pagesPicker = await PagePicker("Innovestech – Pages Picker", 0);

        // ---------- Rich text blocks (replace the v8 macros) ----------
        await b.ContentTypeAsync("iconBlock", "Icon", "icon-favorite", isElement: true,
            description: "A Font Awesome icon. Replaces the v8 InsertIcon macro.", groups:
            new GroupDef("content", "Content",
                new PropDef("iconClass", "Icon classes", text, "Font Awesome classes, e.g. \"fa-solid fa-phone text-secondary\".", Mandatory: true),
                new PropDef("iconSize", "Icon size", iconSize)));

        await b.ContentTypeAsync("buttonBlock", "Button", "icon-link", isElement: true,
            description: "A button linking to a page. Replaces the v8 InsertButton macro.", groups:
            new GroupDef("content", "Content",
                new PropDef("buttonText", "Button text", text, Mandatory: true),
                new PropDef("buttonLink", "Link to page", pagePicker, Mandatory: true),
                new PropDef("buttonColour", "Colour", buttonColour, "Default is white."),
                new PropDef("showArrow", "Show arrow", toggle)));

        var richText = await b.DataTypeAsync("Innovestech – Rich Text", Constants.PropertyEditors.Aliases.RichText, "Umb.PropertyEditorUi.Tiptap", ValueStorageType.Ntext, new()
        {
            // Class, style, id, span and div support keep the v8 markup (Bootstrap/utility classes, inline alignment) intact.
            ["extensions"] = new[]
            {
                "Umb.Tiptap.RichTextEssentials", "Umb.Tiptap.Block", "Umb.Tiptap.Bold", "Umb.Tiptap.Italic", "Umb.Tiptap.Underline",
                "Umb.Tiptap.Strike", "Umb.Tiptap.Link", "Umb.Tiptap.Anchor", "Umb.Tiptap.BulletList", "Umb.Tiptap.OrderedList",
                "Umb.Tiptap.Heading", "Umb.Tiptap.Blockquote", "Umb.Tiptap.HorizontalRule", "Umb.Tiptap.TextAlign",
                "Umb.Tiptap.Image", "Umb.Tiptap.Figure", "Umb.Tiptap.MediaUpload", "Umb.Tiptap.Embed", "Umb.Tiptap.Table",
                "Umb.Tiptap.HtmlAttributeClass", "Umb.Tiptap.HtmlAttributeStyle", "Umb.Tiptap.HtmlAttributeId",
                "Umb.Tiptap.HtmlAttributeDataset", "Umb.Tiptap.HtmlTagSpan", "Umb.Tiptap.HtmlTagDiv", "Umb.Tiptap.TrailingNode",
            },
            ["toolbar"] = new[]
            {
                new[]
                {
                    new[] { "Umb.Tiptap.Toolbar.SourceEditor" },
                    new[] { "Umb.Tiptap.Toolbar.StyleSelect" },
                    new[] { "Umb.Tiptap.Toolbar.Bold", "Umb.Tiptap.Toolbar.Italic", "Umb.Tiptap.Toolbar.Underline" },
                    new[] { "Umb.Tiptap.Toolbar.TextAlignLeft", "Umb.Tiptap.Toolbar.TextAlignCenter", "Umb.Tiptap.Toolbar.TextAlignRight" },
                    new[] { "Umb.Tiptap.Toolbar.BulletList", "Umb.Tiptap.Toolbar.OrderedList", "Umb.Tiptap.Toolbar.Blockquote", "Umb.Tiptap.Toolbar.HorizontalRule" },
                    new[] { "Umb.Tiptap.Toolbar.Link", "Umb.Tiptap.Toolbar.Unlink" },
                    new[] { "Umb.Tiptap.Toolbar.MediaPicker", "Umb.Tiptap.Toolbar.EmbeddedMedia", "Umb.Tiptap.Toolbar.Table" },
                    new[] { "Umb.Tiptap.Toolbar.BlockPicker" },
                },
            },
            ["blocks"] = new[]
            {
                new Dictionary<string, object> { ["contentElementTypeKey"] = Key("iconBlock"), ["label"] = "Icon – {=iconClass}", ["displayInline"] = false, ["editorSize"] = "small" },
                new Dictionary<string, object> { ["contentElementTypeKey"] = Key("buttonBlock"), ["label"] = "Button – {=buttonText}", ["displayInline"] = false, ["editorSize"] = "small" },
            },
            ["maxImageSize"] = 1200,
            ["overlaySize"] = "medium",
            ["allowedMediaTypes"] = imageType.ToString(),
        });

        // ---------- Page blocks (same aliases and properties as v8) ----------
        await b.ContentTypeAsync("textBlock", "Text Block", "icon-article", isElement: true, groups:
            new GroupDef("blockProperties", "Block Properties",
                new PropDef("styleUsed", "Style Used", style),
                new PropDef("blockWidth", "Block Width", blockWidth),
                new PropDef("alignContent", "Align Content", alignContent),
                new PropDef("text", "Text", richText),
                new PropDef("subStyle", "Sub Style", subStyle)));

        await b.ContentTypeAsync("imageBlock", "Image Block", "icon-picture", isElement: true, groups:
            new GroupDef("blockProperties", "Block Properties",
                new PropDef("blockWidth", "Block Width", blockWidth),
                new PropDef("imageCrop", "Image Crop", imageCrop),
                new PropDef("myImage", "Upload Image", image)));

        await b.ContentTypeAsync("testimonialBlock", "Testimonial Block", "icon-quote", isElement: true, groups:
            new GroupDef("blockProperties", "Block Properties",
                new PropDef("styleUsed", "Style Used", style),
                new PropDef("blockWidth", "Block Width", blockWidth),
                new PropDef("text", "Quote", textarea),
                new PropDef("quotee", "Quotee", text)));

        await b.ContentTypeAsync("caseStudiesBlock", "Case Studies Block", "icon-trophy", isElement: true, groups:
            new GroupDef("blockProperties", "Block Properties",
                new PropDef("blockWidth", "Block Width", blockWidth),
                new PropDef("blockPadding", "Block Padding", padding),
                new PropDef("imageCrop", "Image Crop", imageCrop),
                new PropDef("caseStudies", "Case Studies", pagesPicker)));

        await b.ContentTypeAsync("contactBlock", "Contact Block", "icon-message", isElement: true, groups:
            new GroupDef("blockProperties", "Block Properties",
                new PropDef("styleUsed", "Style Used", style),
                new PropDef("blockWidth", "Block Width", blockWidth),
                new PropDef("text", "Text", richText)));

        var pageBlocks = await b.DataTypeAsync("Innovestech – Page Blocks", Constants.PropertyEditors.Aliases.BlockList, "Umb.PropertyEditorUi.BlockList", ValueStorageType.Ntext, new()
        {
            ["blocks"] = new (string alias, string label)[]
            {
                ("textBlock", "Text – {=styleUsed} {=blockWidth}"),
                ("imageBlock", "Image – {=blockWidth}"),
                ("testimonialBlock", "Testimonial – {=quotee}"),
                ("caseStudiesBlock", "Case Studies"),
                ("contactBlock", "Contact Block"),
            }.Select(x => new Dictionary<string, object>
            {
                ["contentElementTypeKey"] = Key(x.alias),
                ["label"] = x.label,
                ["editorSize"] = "medium",
                ["forceHideContentEditorInOverlay"] = false,
            }).ToArray(),
            ["validationLimit"] = new Dictionary<string, object> { ["min"] = 0 },
            ["useSingleBlockMode"] = false,
            ["useLiveEditing"] = false,
            ["useInlineEditingAsDefault"] = false,
        });

        // ---------- Composition ----------
        await b.ContentTypeAsync("master", "Master", "icon-layout", description: "Shared page fields.", groups:
        [
            new GroupDef("pageProperties", "Page Properties",
                new PropDef("headerImage", "Header Image", image),
                new PropDef("headerText", "Header Text", richText),
                new PropDef("pageBlocks", "Page Blocks", pageBlocks),
                new PropDef("secondaryBlocks", "Secondary Blocks", pageBlocks)),
            new GroupDef("genericProperties", "Generic Properties",
                new PropDef("umbracoNaviHide", "Hide from navigation", toggle),
                new PropDef("hideInXmlSitemap", "Hide in XML sitemap", toggle, "Also adds noindex to the page.")),
            new GroupDef("seo", "SEO",
                new PropDef("sEOTitle", "SEO Title", text, "Defaults to the page name."),
                new PropDef("sEODescription", "SEO Description", textarea, "Around 155 characters."),
                new PropDef("opengraphImage", "Opengraph Image", image)),
        ]);

        // ---------- Pages ----------
        await b.ContentTypeAsync("homePage", "Home Page", "icon-home", allowedAsRoot: true, compositions: ["master"]);
        await b.ContentTypeAsync("standardPage", "Standard Page", "icon-document", compositions: ["master"]);
        await b.ContentTypeAsync("blogLanding", "Blog Landing", "icon-thumbnails-small", compositions: ["master"], groups:
            new GroupDef("pageProperties", "Page Properties",
                new PropDef("styleUsed", "Style Used", style),
                new PropDef("flexDirection", "Flex Direction", flexDirection)));
        await b.ContentTypeAsync("blogEntry", "Blog Entry", "icon-trophy", description: "A case study.", compositions: ["master"], groups:
            new GroupDef("pageProperties", "Page Properties",
                new PropDef("companySynopsis", "Company Synopsis", text),
                new PropDef("whatDoTheyDo", "What do they do?", richText),
                new PropDef("howDoWeHelp", "How do we help?", richText),
                new PropDef("companyURL", "Company URL", text)));
        await b.ContentTypeAsync("siteMap", "Site Map", "icon-sitemap");

        // ---------- Settings tree (not routed by the React site) ----------
        await b.ContentTypeAsync("settings", "Settings", "icon-settings", allowedAsRoot: true);
        await b.ContentTypeAsync("mainNavigation", "Main Navigation", "icon-navigation");
        await b.ContentTypeAsync("navigationItem", "Navigation Item", "icon-link", groups:
            new GroupDef("navigation", "Navigation",
                new PropDef("pageName", "Page Name", text),
                new PropDef("pageLink", "Page Link", pagePicker),
                new PropDef("subPages", "Sub Pages", pagePicker),
                new PropDef("mobileOnly", "Mobile Only", toggle),
                new PropDef("desktopOnly", "Desktop Only", toggle)));
        await b.ContentTypeAsync("eMailTemplates", "e-mail templates", "icon-message", groups:
            new GroupDef("template", "Template",
                new PropDef("subject", "Subject", text),
                new PropDef("body", "Body", richText)));

        // ---------- Structure rules (as v8, minus the dropped types) ----------
        await b.AllowChildrenAsync("homePage", "blogLanding", "standardPage", "siteMap");
        await b.AllowChildrenAsync("blogLanding", "blogEntry", "standardPage");
        await b.AllowChildrenAsync("settings", "mainNavigation", "eMailTemplates");
        await b.AllowChildrenAsync("mainNavigation", "navigationItem");
        await b.AllowChildrenAsync("eMailTemplates", "eMailTemplates");
    }
}
