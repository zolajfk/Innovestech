import type { MetadataRoute } from 'next';

/** robots.txt: everything may be crawled; points search engines at the /sitemap/ XML (same URL as v8). */
export default function robots(): MetadataRoute.Robots {
  const site = process.env.SITE_URL ?? 'https://www.innovestech.co.uk';
  return {
    rules: { userAgent: '*', allow: '/', disallow: '/api/' },
    sitemap: `${site}/sitemap/`,
  };
}
