namespace Innovestech.Cms.Import;

/// <summary>
/// Settings for the one-off Umbraco 8 content import ("Innovestech:Import" in configuration).
/// The "Import v8 content" launch profile sets Run=true through an environment variable,
/// so nothing needs to change in appsettings to run it.
/// </summary>
public class ImportOptions
{
    public const string Section = "Innovestech:Import";

    /// <summary>Run the import when the site starts. Off by default.</summary>
    public bool Run { get; set; }

    /// <summary>The v8 export JSON. Relative paths are resolved from the CMS project folder.</summary>
    public string ExportFile { get; set; } = @"..\..\Innovestech_Umbraco\App_Data\Export\content-export.json";

    /// <summary>The v8 site folder, used to find media files (their paths start with /media/...).</summary>
    public string V8SiteRoot { get; set; } = @"..\..\Innovestech_Umbraco";
}
