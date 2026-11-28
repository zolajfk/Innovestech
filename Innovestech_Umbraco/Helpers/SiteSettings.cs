using System;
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
                throw new ConfigurationErrorsException($"Missing appSetting '{key}'. {DescribeSecretsFile()}");
            return value;
        }

        /// <summary>Explains where appSettings is looking for the external file, to make a missing setting easy to diagnose.</summary>
        private static string DescribeSecretsFile()
        {
            try
            {
                var config = System.Web.Configuration.WebConfigurationManager.OpenWebConfiguration("~");
                var fileAttribute = config.AppSettings.File;
                if (string.IsNullOrEmpty(fileAttribute))
                    return $"Web.config at '{config.FilePath}' has no file attribute on <appSettings> - add file=\"secrets.config\".";

                var fullPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(config.FilePath), fileAttribute);
                return System.IO.File.Exists(fullPath)
                    ? $"<appSettings file=\"{fileAttribute}\"> points to '{fullPath}', which exists but does not contain this key."
                    : $"<appSettings file=\"{fileAttribute}\"> points to '{fullPath}', which does not exist.";
            }
            catch (Exception ex)
            {
                return $"Check secrets.config (could not inspect Web.config: {ex.Message}).";
            }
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
