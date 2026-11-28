using Innovestech_Umbraco.Helpers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data;

using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using TSPadel_Umbraco.Extensions;
using TSPadel_Umbraco.Models;
using Umbraco.Core;
using Umbraco.Web.Mvc;

namespace TSPadel_Umbraco.Controller
{
    public class ContactSurfaceController : SurfaceController
    {
        // GET: ContactSurface
        [HttpPost]
        public async Task<ActionResult> ContactBlock(ContactFormModel contactFormModel)
        {
            double recp = await IsReCaptchaValid(contactFormModel.recaptchaResponse);

            if (recp >= SiteSettings.RecaptchaMinScore)
            {
            
                DataTable dtContactRequest = DatabaseFunctions.saveContactRequest(contactFormModel);

                string relativePathAdmin = "~/emails/AdminEmail.html";
                string absolutePathAdmin = Server.MapPath(relativePathAdmin);
                var emailBodyAdmin = "";
                try
                {
                    emailBodyAdmin = System.IO.File.ReadAllText(absolutePathAdmin);
                }
                catch (Exception ex)
                {
                    //return Content($"Error reading file: {ex.Message}");
                    System.IO.File.WriteAllText(Server.MapPath("~/emails/thefile.html"), ex.Message);
                }

                string relativePathClient = "~/emails/ClientEmail.html";
                string absolutePathClient = Server.MapPath(relativePathClient);
                var emailBodyClient = "";
                try
                {
                    emailBodyClient = System.IO.File.ReadAllText(absolutePathClient);
                }
                catch (Exception ex)
                {
                    //return Content($"Error reading file: {ex.Message}");
                    System.IO.File.WriteAllText(Server.MapPath("~/emails/thefile.html"), ex.Message);
                }

                emailBodyAdmin=emailBodyAdmin.Replace("{FirstName}", contactFormModel.First_Name).Replace("{LastName}", contactFormModel.Last_Name).Replace("{Email}", contactFormModel.Email_Address).Replace("{Phone}", contactFormModel.Phone_Number).Replace("{Message}", contactFormModel.Contact_Message).Replace("{Year}",DateTime.Now.Year.ToString()).Replace("{LongDateTime}", DateTime.Now.ToString("dddd, dd MMMM yyyy") + " at " + DateTime.Now.ToString("HH:mm"));
                emailBodyClient=emailBodyClient.Replace("{FirstName}", contactFormModel.First_Name).Replace("{LastName}", contactFormModel.Last_Name).Replace("{Email}", contactFormModel.Email_Address).Replace("{Phone}", contactFormModel.Phone_Number).Replace("{Message}", contactFormModel.Contact_Message).Replace("{Year}", DateTime.Now.Year.ToString()).Replace("{LongDateTime}", DateTime.Now.ToString("dddd, dd MMMM yyyy") + " at " + DateTime.Now.ToString("HH:mm")); ;

                var sendEmailAdmin = new SendEmail(SiteSettings.EmailSender, SiteSettings.EmailAdminRecipient, emailBodyAdmin, "New Website Contact");

                await sendEmailAdmin.SendEmailAsync();

                var sendEmailClient = new SendEmail(SiteSettings.EmailSender, contactFormModel.Email_Address, emailBodyClient, "Innovestech Contact");

                await sendEmailClient.SendEmailAsync();
                return Json(new { success = true, recpa = recp }, JsonRequestBehavior.AllowGet);

            }
            else
            {
                return Json(new { success = false, recpa = recp }, JsonRequestBehavior.AllowGet);
            }
        }

        private async Task<double> IsReCaptchaValid(string recaptchaResponse)
        {
            if (string.IsNullOrEmpty(recaptchaResponse))
            {
                return 0;
            }

            // POSTs to Google's siteverify endpoint so the secret key is not sent in a URL
            var verifier = new RecaptchaVerifier(SiteSettings.RecaptchaSecretKey);
            var result = await verifier.VerifyAsync(recaptchaResponse);

            return result.Success ? result.Score : 0;
        }
    }
}