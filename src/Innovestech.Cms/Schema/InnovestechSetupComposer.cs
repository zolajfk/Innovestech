using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;

namespace Innovestech.Cms.Schema;

public class InnovestechSetupComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.AddTransient<SchemaBuilder>();
        builder.Services.AddTransient<InnovestechSchema>();
        builder.Services.Configure<Import.ImportOptions>(builder.Config.GetSection(Import.ImportOptions.Section));
        builder.Services.AddTransient<Import.V8Importer>();
        builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, InnovestechSetupHandler>();

        // Headless: the Content Delivery API is always on. PublicAccess and ApiKey come from appsettings:
        // open locally, key-only on the server (appsettings.Production.json, see docs\deployment-guide.md).
        builder.Services.Configure<DeliveryApiSettings>(o =>
        {
            o.Enabled = true;
            o.Media.Enabled = true;
        });
    }
}

/// <summary>
/// On every start: makes sure the Innovestech schema exists (creates only what is missing) and sets en-GB
/// as the only language. Safe to run repeatedly. When Innovestech:Import:Run is true (the "Import v8 content"
/// launch profile) it then imports the Umbraco 8 content.
/// </summary>
public class InnovestechSetupHandler(
    IRuntimeState runtimeState,
    InnovestechSchema schema,
    ILanguageService languageService,
    Microsoft.Extensions.Options.IOptions<Import.ImportOptions> importOptions,
    IServiceProvider services,
    ILogger<InnovestechSetupHandler> logger) : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken)
    {
        if (runtimeState.Level != RuntimeLevel.Run) return;
        try
        {
            await EnsureEnglishUkAsync();
            await schema.CreateAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Innovestech setup failed");
            return;
        }

        if (importOptions.Value.Run)
        {
            await services.GetRequiredService<Import.V8Importer>().RunAsync();
        }
    }

    private async Task EnsureEnglishUkAsync()
    {
        var all = (await languageService.GetAllAsync()).ToList();
        if (all.Any(l => l.IsoCode == "en-GB" && l.IsDefault)) return;

        var userKey = Constants.Security.SuperUserKey;
        var gb = all.FirstOrDefault(l => l.IsoCode == "en-GB");
        if (gb is null)
        {
            var created = await languageService.CreateAsync(new Language("en-GB", "English (United Kingdom)") { IsDefault = true }, userKey);
            if (!created.Success) throw new InvalidOperationException($"en-GB language failed: {created.Status}");
        }
        else
        {
            gb.IsDefault = true;
            await languageService.UpdateAsync(gb, userKey);
        }

        // Remove the installer's en-US so editors only ever see one language.
        if (all.Any(l => l.IsoCode == "en-US"))
            await languageService.DeleteAsync("en-US", userKey);
        logger.LogInformation("Innovestech: default language set to en-GB");
    }
}
