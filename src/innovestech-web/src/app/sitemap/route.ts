import { getAll, ROUTABLE } from '@/lib/umbraco';

/**
 * The XML sitemap at /sitemap/, the same URL and format as the v8 SiteMap template.
 * Pages ticked "Hide in XML sitemap" are left out, as in v8. (v8 listed only pages below Home; Home is
 * included here as well.)
 */
export async function GET() {
  const site = process.env.SITE_URL ?? 'https://www.innovestech.co.uk';
  const pages = (await Promise.all(ROUTABLE.map((t) => getAll(t)))).flat()
    .filter((p) => !p.properties.hideInXmlSitemap)
    .sort((a, b) => a.route.path.localeCompare(b.route.path));

  const urls = pages.map((p) => {
    const lastmod = p.updateDate ? `\n    <lastmod>${new Date(p.updateDate).toISOString().slice(0, 19)}+00:00</lastmod>` : '';
    return `  <url>\n    <loc>${site}${p.route.path}</loc>${lastmod}\n  </url>`;
  });

  const xml = `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${urls.join('\n')}
</urlset>
`;
  return new Response(xml, { headers: { 'Content-Type': 'text/xml; charset=utf-8' } });
}
