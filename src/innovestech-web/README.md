# Innovestech website (Next.js)

React front end for the headless Umbraco 17 CMS in `../Innovestech.Cms`. It follows the same setup as the
Zola Systems site: Next.js 16 App Router, the Umbraco Content Delivery API, and a catch-all route that renders
each Umbraco page by its document type.

The design is the Umbraco 8 site's: Bootstrap 5.3.8, Font Awesome 6.4.2 and the v8 `global2.css` overrides
(now `src/styles/site.css`).

## Running locally

1. Start the CMS (`dotnet run` in `src/Innovestech.Cms`).
2. Copy `.env.example` to `.env.local` and fill it in.
3. In this folder:

   ```
   npm install
   npm run dev
   ```

4. Open http://localhost:3000.

## Settings (`.env.local` locally, environment variables on the server)

None are needed to browse the site locally; the contact form and Google Analytics need theirs.

| Variable | What it is |
|---|---|
| `UMBRACO_URL` | CMS address. Default `http://localhost:44866` |
| `UMBRACO_API_KEY` | Delivery API key (preview only) |
| `NEXT_PUBLIC_MEDIA_URL` | Where `/media/...` images are loaded from. Default: the local CMS in development |
| `SITE_URL` | Public site address for canonical URLs, the sitemap and robots.txt |
| `REVALIDATE_SECRET` | Shared secret for the Umbraco publish webhook (`x-innovestech-secret` header) |
| `NEXT_PUBLIC_GA_ID` | Google Analytics 4 ID, e.g. `G-LGD2G5H1M2`. Leave unset for no tracking |
| `NEXT_PUBLIC_RECAPTCHA_SITE_KEY` | reCAPTCHA v3 site key (public) |
| `RECAPTCHA_SECRET_KEY` | reCAPTCHA v3 secret key |
| `RECAPTCHA_MIN_SCORE` | Lowest score accepted, default `0.5` |
| `GRAPH_TENANT_ID`, `GRAPH_CLIENT_ID`, `GRAPH_CLIENT_SECRET` | Microsoft Graph app registration used to send the emails |
| `EMAIL_SENDER` | Mailbox the emails are sent from, e.g. `hello@innovestech.co.uk` |
| `EMAIL_ADMIN_RECIPIENT` | Where enquiries go, e.g. `hello@innovestech.co.uk` |

`NEXT_PUBLIC_*` values are built into the site, so rebuild after changing them.

## Where things are

| Path | What it does |
|---|---|
| `src/lib/umbraco.ts` | All calls to the Umbraco Delivery API (cached, refreshed by `/api/revalidate/`) |
| `src/app/[[...slug]]/page.tsx` | Renders any Umbraco page by its URL |
| `src/app/layout.tsx` | Header, navigation, footer around every page |
| `src/components/` | Page templates and blocks |
| `src/redirects.json` | Old v8 URLs redirected to their new pages (301) |
| `public/images/` | Logos copied from the v8 `Images` folder |
