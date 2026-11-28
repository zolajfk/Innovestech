# Innovestech – Setup & Deployment Guide

Two new IIS sites on the Windows Server (2016) next to the Zola site, the SQL Server 2017 database, Cloudflare in front.
The same pattern as the Zola site, so the server prerequisites are already installed.

```
Visitors ──► Cloudflare ──► IIS on the server (HTTPS, Cloudflare Origin certificate)
                              ├─ www.innovestech.co.uk ── HttpPlatformHandler ──► Next.js (node server.js)
                              │                                                      │ reads content over
                              └─ cms.innovestech.co.uk ── ASP.NET Core Module ──► Umbraco 17 ◄┘ http://127.0.0.1:8082
                                                                                    │
                                                                                    ▼
                                                                    SQL Server (Innovestech_Umbraco17)
```

## How to read this guide

| Label | Meaning |
|---|---|
| 💻 **Your PC** | Your development PC (`C:\Development\Innovestech`). It has the .NET 10 SDK and Node.js. |
| 🖥️ **Server** | The Windows Server that hosts the site (over Remote Desktop). |
| **PowerShell** | Start menu → *PowerShell*. "*as Administrator*" = right-click → *Run as administrator*. |
| **IIS Manager** | 🖥️ Start menu → *Internet Information Services (IIS) Manager*. |
| **SSMS** | SQL Server Management Studio. |

**Approach:** build and publish on your PC, copy the finished folders to the server, set up IIS and SQL Server there.
The server never needs the source code, the .NET SDK or npm.

| | Your PC | Server |
|---|---|---|
| Umbraco output | `C:\Publish\innovestech-cms` | `D:\Sites\innovestech-cms` |
| Next.js output | `C:\Publish\innovestech-web` | `D:\Sites\innovestech-web` |

**Port 8082:** the Zola CMS already uses 8081 for its private binding, so Innovestech uses **8082**. If that is taken,
pick another and use it everywhere below.

**Order:** 1 → 2 → 3 → 4 (Umbraco must be live before step 5, because the Next.js build reads its content) → 5 → 6 → 7 (go-live).
Until step 7 the current v8 site keeps running on www and nothing changes for visitors.

---

## 1. Prerequisites — 🖥️ Server

Already in place for the Zola site: IIS, the **.NET 10 Hosting Bundle**, **Node.js**, **HttpPlatformHandler**.

**HTTPS certificate:** a Cloudflare Origin certificate for `innovestech.co.uk` and `*.innovestech.co.uk`, made and imported
exactly as in the Zola guide's *Appendix A*, but for the Innovestech zone. It then shows in IIS as **CloudFlare Origin Certificate**
(if there are two with that name, check the *Issued To* / expiry in the IIS certificate list).

**Cloudflare DNS (Innovestech zone):** add `cms` as an **A** record to the server's public IP, **Proxied**. Leave `www` alone until step 7.
SSL/TLS mode must be **Full (strict)**, and **Rocket Loader off** (it breaks the Umbraco backoffice).

---

## 2. Copy the database — 💻 Your PC → 🖥️ Server, SSMS

The content was imported and checked on your dev database, so the server gets a copy of it (no re-import needed).

1. 💻 SSMS, connected to your **dev** SQL Server → right-click **Innovestech_Umbraco17** → *Tasks* → **Back Up…** →
   Backup type **Full**, destination a `.bak` file → **OK**.
2. Copy the `.bak` to the server.
3. 🖥️ SSMS on the server → right-click **Databases** → **Restore Database…** → *Device* → the `.bak` → database name
   `Innovestech_Umbraco17` → **OK**.

Your backoffice login (the one you made in the dev installer) comes with the database.

---

## 3. Umbraco CMS (`cms.innovestech.co.uk`)

### 3.1 Publish — 💻 Your PC, PowerShell

```powershell
cd C:\Development\Innovestech
Set-ExecutionPolicy -Scope Process Bypass      # allows running the script in this window only
.\scripts\publish-cms.ps1 -Out C:\Publish\innovestech-cms
```

### 3.2 Copy to the server — 💻 → 🖥️

1. Copy `C:\Publish\innovestech-cms` to the server as `D:\Sites\innovestech-cms` (zip it, copy over Remote Desktop, extract).
2. Also copy the **media files**: your PC's `C:\Development\Innovestech\src\Innovestech.Cms\wwwroot\media` folder to
   `D:\Sites\innovestech-cms\wwwroot\media` (they are not in the publish output).

### 3.3 App pool and website — 🖥️ IIS Manager

1. **Application Pools** → *Add Application Pool…* → Name `InnovestechCms`, .NET CLR version **No Managed Code** → **OK**.
2. **Sites** → *Add Website…*
   - Site name `innovestech-cms`, application pool `InnovestechCms`, physical path `D:\Sites\innovestech-cms`
   - Binding: **https**, port **443**, host name `cms.innovestech.co.uk`, tick **Require Server Name Indication**,
     certificate: the Innovestech **CloudFlare Origin Certificate** → **OK**
3. Select the site → **Bindings…** → **Add…** → type **http**, IP address **127.0.0.1**, port **8082**, host name empty → **OK**.
   This private binding is how Next.js reads content; it only answers on the server itself.

### 3.4 Permissions — 🖥️ Server

PowerShell *as Administrator*:
```powershell
icacls D:\Sites\innovestech-cms /grant "IIS APPPOOL\InnovestechCms:(OI)(CI)M"
```

SSMS → *New Query*:
```sql
CREATE LOGIN [IIS APPPOOL\InnovestechCms] FROM WINDOWS;
USE Innovestech_Umbraco17;
CREATE USER [IIS APPPOOL\InnovestechCms] FOR LOGIN [IIS APPPOOL\InnovestechCms];
ALTER ROLE db_owner ADD MEMBER [IIS APPPOOL\InnovestechCms];
```

### 3.5 Settings file — 🖥️ Server

1. Make two random secrets — PowerShell, run this **twice**, keep both (e.g. in your password manager):
   ```powershell
   $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
   ```
   - Secret 1 = **Delivery API key** (CMS and Next.js)
   - Secret 2 = **Revalidate secret** (steps 5 and 6)
2. Notepad → paste, replace `<Delivery API key>`, save as `D:\Sites\innovestech-cms\appsettings.Production.json`
   (*Save as type* **All Files**):
   ```json
   {
     "ConnectionStrings": {
       "umbracoDbDSN": "Server=.;Database=Innovestech_Umbraco17;Integrated Security=true;TrustServerCertificate=true",
       "umbracoDbDSN_ProviderName": "Microsoft.Data.SqlClient"
     },
     "Umbraco": {
       "CMS": {
         "DeliveryApi": {
           "PublicAccess": false,
           "ApiKey": "<Delivery API key>",
           "Media": { "PublicAccess": false }
         },
         "WebRouting": { "UmbracoApplicationUrl": "https://cms.innovestech.co.uk/" },
         "Global": { "UseHttps": true },
         "ModelsBuilder": { "ModelsMode": "Nothing" }
       }
     }
   }
   ```
   `Server=.` = SQL Server on this machine, default instance (named instance: e.g. `Server=.\\SQL2017`).
   With `PublicAccess: false` only the website (which has the key) can read content. Media files under `/media/` stay public.

### 3.6 First start and check — browser + 🖥️ PowerShell

1. Browse to **https://cms.innovestech.co.uk/umbraco** and log in with your dev backoffice login.
   (No installer: the database is already set up. The schema step on start-up only adds what is missing.)
2. Check **Content**: *Innovestech* with its pages, and *Settings*. Open a page with images to check the media copied.
3. Check the content API — 🖥️ PowerShell:
   ```powershell
   Invoke-RestMethod -Headers @{ 'Api-Key' = '<Delivery API key>' } http://127.0.0.1:8082/umbraco/delivery/api/v2/content/item/ | Select-Object name, contentType
   ```
   It should print `Innovestech  homePage`. Without the header it should now be refused (401).

> **Do not** add a domain (*Culture and Hostnames*) to the Innovestech node. The CMS is headless; Next.js owns the public domain.

---

## 4. reCAPTCHA and email keys — check before step 5

- **reCAPTCHA** (Google reCAPTCHA admin console): the key's **Domains** must include `www.innovestech.co.uk`
  (and `innovestech.co.uk`). Remove `localhost` after go-live if you added it for testing.
- **Graph:** the app registration used by the v8 site, with the client secret you rotated. The sender mailbox
  (`hello@innovestech.co.uk`) must be one the app may send as.

---

## 5. Next.js website

### 5.1 Build — 💻 Your PC, PowerShell

The build prerenders every page from the live CMS. `NEXT_PUBLIC_` values are built into the site, so set them here.

```powershell
cd C:\Development\Innovestech
Set-ExecutionPolicy -Scope Process Bypass
$env:UMBRACO_URL = "https://cms.innovestech.co.uk"
$env:UMBRACO_API_KEY = "<Delivery API key>"
$env:NEXT_PUBLIC_MEDIA_URL = "https://cms.innovestech.co.uk"
$env:SITE_URL = "https://www.innovestech.co.uk"
$env:NEXT_PUBLIC_GA_ID = "G-LGD2G5H1M2"
$env:NEXT_PUBLIC_RECAPTCHA_SITE_KEY = "<reCAPTCHA site key>"
.\scripts\publish-web.ps1 -Out C:\Publish\innovestech-web
```
The script stops if `src\innovestech-web\.env.local` exists (your local keys would otherwise be built in): rename it
to `.env.local.off` for the build and back afterwards.

### 5.2 Copy to the server — 💻 → 🖥️

Copy `C:\Publish\innovestech-web` to the server as `D:\Sites\innovestech-web`.

### 5.3 App pool and website — 🖥️ IIS Manager

1. **Application Pools** → Name `InnovestechWeb`, **No Managed Code** → **OK**.
2. **Sites** → *Add Website…* → site name `innovestech-web`, pool `InnovestechWeb`, path `D:\Sites\innovestech-web`.
   - **Binding for testing:** **https**, port **443**, host name `new.innovestech.co.uk`, **Require SNI**, the Innovestech certificate.
     (Add `new` as a Proxied **A** record in Cloudflare.) The www binding is moved here at go-live (step 7).

### 5.4 web.config — 🖥️ Notepad

Create `D:\Sites\innovestech-web\web.config` (*Save as type* **All Files**) and fill in the placeholders.
Created once; later publishes never overwrite it. It holds secrets — keep it off any share.

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <system.webServer>
    <handlers>
      <add name="httpPlatformHandler" path="*" verb="*" modules="httpPlatformHandler" resourceType="Unspecified" />
    </handlers>
    <httpPlatform processPath="C:\Program Files\nodejs\node.exe" arguments="server.js"
                  startupTimeLimit="60" stdoutLogEnabled="true" stdoutLogFile=".\logs\node">
      <environmentVariables>
        <environmentVariable name="PORT" value="%HTTP_PLATFORM_PORT%" />
        <environmentVariable name="HOSTNAME" value="127.0.0.1" />
        <environmentVariable name="NODE_ENV" value="production" />
        <environmentVariable name="UMBRACO_URL" value="http://127.0.0.1:8082" />
        <environmentVariable name="UMBRACO_API_KEY" value="<Delivery API key>" />
        <environmentVariable name="SITE_URL" value="https://www.innovestech.co.uk" />
        <environmentVariable name="REVALIDATE_SECRET" value="<Revalidate secret>" />
        <environmentVariable name="RECAPTCHA_SECRET_KEY" value="<reCAPTCHA secret key>" />
        <environmentVariable name="RECAPTCHA_MIN_SCORE" value="0.5" />
        <environmentVariable name="GRAPH_TENANT_ID" value="<tenant id>" />
        <environmentVariable name="GRAPH_CLIENT_ID" value="<client id>" />
        <environmentVariable name="GRAPH_CLIENT_SECRET" value="<client secret>" />
        <environmentVariable name="EMAIL_SENDER" value="hello@innovestech.co.uk" />
        <environmentVariable name="EMAIL_ADMIN_RECIPIENT" value="hello@innovestech.co.uk" />
      </environmentVariables>
    </httpPlatform>
    <httpErrors existingResponse="PassThrough" />
  </system.webServer>
</configuration>
```

### 5.5 Permissions and test — 🖥️ Server

```powershell
icacls D:\Sites\innovestech-web /grant "IIS APPPOOL\InnovestechWeb:(OI)(CI)M"
```
Browse to **https://new.innovestech.co.uk**: every page, the menu, the case study logos and images, and send one test
enquiry from the Contact page. If the site does not start, look in `D:\Sites\innovestech-web\logs\`.
(reCAPTCHA needs `new.innovestech.co.uk` in its domain list for this test.)

---

## 6. Instant updates when you publish — Umbraco backoffice

https://cms.innovestech.co.uk/umbraco → **Settings** → **Webhooks** → **Create**:
- **URL:** `https://www.innovestech.co.uk/api/revalidate/` (use `new.innovestech.co.uk` until go-live)
- **Events:** Content Published, Content Unpublished, Content Deleted (and Media Saved if you replace images)
- **Headers:** `x-innovestech-secret` = secret 2 (Revalidate secret)
- **Save**, publish a page and check the change appears. Without the webhook, content still refreshes once a day.

---

## 7. Go-live

1. 🖥️ IIS Manager: **stop** the old v8 Innovestech site, or edit its bindings and give it a spare host name
   (e.g. `old.innovestech.co.uk`) so it stays available to roll back to.
2. Site `innovestech-web` → **Bindings…** → add **https** / 443 / `www.innovestech.co.uk` (SNI, Innovestech certificate),
   and the same for `innovestech.co.uk` if it is served directly (or use a Cloudflare *Redirect Rule* from the bare domain to www).
3. Cloudflare: check `www` (and the root) point at this server, **Proxied**.
4. Update the webhook URL (step 6) to `https://www.innovestech.co.uk/api/revalidate/`.
5. Checks: the home page, `/about-us` → `/about-innovestech/` (redirect), `/sitemap/`, `/robots.txt`, a test enquiry,
   and Google Analytics *Realtime* showing your visit.
6. In Google Search Console, resubmit `https://www.innovestech.co.uk/sitemap/`.

**Rolling back:** move the www binding back to the v8 site and start it again.

---

## 8. Releasing changes later

| What changed | Do this |
|---|---|
| Content only | Nothing. Publish in Umbraco. |
| Front-end code (`src\innovestech-web`) | 💻 run 5.1 → 🖥️ **stop** site `innovestech-web` → copy the new files over `D:\Sites\innovestech-web` (keep `web.config` and `logs`) → **start** the site. |
| Umbraco code (`src\Innovestech.Cms`) | 💻 run 3.1 → 🖥️ **stop** site `innovestech-cms` → copy over `D:\Sites\innovestech-cms` (keep `appsettings.Production.json`, `wwwroot\media`, `umbraco\Data`) → **start** the site. |

---

## 9. Everyday editing

- **Pages:** Content → Innovestech → the page → *Page Blocks*: Text, Image, Testimonial, Case Studies and Contact blocks
  with the same style / width / alignment options as before.
- **Icons and buttons in text:** in a Text block's editor, the **block picker** button inserts an *Icon* (Font Awesome
  classes and a size) or a *Button* (text, page, colour, arrow) — these replace the old macros.
- **New case study:** right-click *Case Studies* → Create → Blog Entry. Its *Header Image* is the logo; add it to the
  Home page *Case Studies* block to show it in the logo strip.
- **Menu:** Content → Settings → Main Navigation (add, reorder or hide items).
