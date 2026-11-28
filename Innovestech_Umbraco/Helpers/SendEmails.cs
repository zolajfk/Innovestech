using Microsoft.Identity.Client;
using Newtonsoft.Json;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace Innovestech_Umbraco.Helpers
{
    public class SendEmail
    {
        // Built once and reused so MSAL can cache the Graph access token between emails.
        private static readonly Lazy<IConfidentialClientApplication> confidentialClientApp =
            new Lazy<IConfidentialClientApplication>(() => ConfidentialClientApplicationBuilder
                .Create(SiteSettings.GraphClientId)
                .WithClientSecret(SiteSettings.GraphClientSecret)
                .WithAuthority(new Uri($"https://login.microsoftonline.com/{SiteSettings.GraphTenantId}/v2.0"))
                .Build());

        private static readonly HttpClient httpClient = new HttpClient();

        private readonly string senderEmail;
        private readonly string recipientEmail;
        private readonly string emailBody;
        private readonly string emailSubject;

        public SendEmail(string senderEmail, string recipientEmail, string emailBody, string emailSubject)
        {
            this.senderEmail = senderEmail;
            this.recipientEmail = recipientEmail;
            this.emailBody = emailBody;
            this.emailSubject = emailSubject;
        }

        public async Task SendEmailAsync()
        {
            // Define the scopes for Microsoft Graph
            string[] scopes = new string[] { "https://graph.microsoft.com/.default" };

            try
            {
                // Acquire token for Microsoft Graph API using client credentials flow
                AuthenticationResult authResult = await confidentialClientApp.Value.AcquireTokenForClient(scopes).ExecuteAsync();
                string accessToken = authResult.AccessToken;

                // Set up the email content in JSON format for the Graph API
                var emailContent = new
                {
                    message = new
                    {
                        subject = emailSubject,
                        body = new
                        {
                            contentType = "html",
                            content = emailBody
                        },
                        toRecipients = new[]
                        {
                        new
                        {
                            emailAddress = new
                            {
                                address = recipientEmail  // Use recipient email passed from the constructor
                            }
                        }
                    }
                    }
                };

                // Convert email content to JSON string
                var jsonContent = JsonConvert.SerializeObject(emailContent);

                // Use HttpClient to send the email
                // Set the request URL for Microsoft Graph API
                var requestUrl = $"https://graph.microsoft.com/v1.0/users/{senderEmail}/sendMail";

                using (var request = new HttpRequestMessage(HttpMethod.Post, requestUrl))
                {
                    // Set the access token per request (the HttpClient is shared)
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                    // Attach the email data
                    request.Content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                    // Make the POST request to send the email
                    var response = await httpClient.SendAsync(request);

                    // Check the response
                    if (response.IsSuccessStatusCode)
                    {
                        Console.WriteLine("Email sent successfully.");
                    }
                    else
                    {
                        Console.WriteLine($"Failed to send email. Status code: {response.StatusCode}");
                        var errorMessage = await response.Content.ReadAsStringAsync();
                        Console.WriteLine($"Error: {errorMessage}");
                    }
                }
            }
            catch (MsalException ex)
            {
                Console.WriteLine($"Error acquiring token: {ex.Message}");
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"Error sending email: {ex.Message}");
            }
        }
    }
}