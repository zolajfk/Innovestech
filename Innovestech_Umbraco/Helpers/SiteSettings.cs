using System.Configuration;
using System.Globalization;

namespace Innovestech_Umbraco.Helpers
{
    /// <summary>
    /// Typed access to site settings held in appSettings.
    /// Values are merged in from secrets.config via &lt;appSettings file="secrets.config"&gt; in Web.config,
    /// and can be overridden per environment (e.g. Azure App Service application settings).
    /// </summary>
    public static class SiteSettings
    {
        private static string Get(string key)
        {
            var value = ConfigurationManager.AppSettings[key];
            if (string.IsNullOrWhiteSpace(value))
                throw new ConfigurationErrorsException($"Missing appSetting '{key}'. Check secrets.config.");
            return value;
        }

        private static string GetOptional(string key) => ConfigurationManager.AppSettings[key];

        // Microsoft Graph (email sending)
        public static string GraphTenantId => Get("Graph:TenantId");
        public static string GraphClientId => Get("Graph:ClientId");
        public static string GraphClientSecret => Get("Graph:ClientSecret");

        // Email addresses
        public static string EmailSender => Get("Email:Sender");
        public static string EmailAdminRecipient => Get("Email:AdminRecipient");

        // Google reCAPTCHA v3
        public static string RecaptchaSiteKey => Get("Recaptcha:SiteKey");
        public static string RecaptchaSecretKey => Get("Recaptcha:SecretKey");
        public static double RecaptchaMinScore =>
            double.TryParse(GetOptional("Recaptcha:MinScore"), NumberStyles.Float, CultureInfo.InvariantCulture, out var score)
                ? score
                : 0.5;

        // Google Analytics 4 - leave empty to disable (e.g. on dev/staging)
        public static string GaMeasurementId => GetOptional("GoogleAnalytics:MeasurementId");
    }
}
