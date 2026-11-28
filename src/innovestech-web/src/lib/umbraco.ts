import { cacheLife, cacheTag } from 'next/cache';
import type { ContentItem, NavigationItem, NavLink } from './types';

/**
 * Server-side access to the Umbraco Content Delivery API.
 * Everything is cached with the 'umbraco' tag; Umbraco's publish webhook calls /api/revalidate/ to refresh it.
 */

const API = `${process.env.UMBRACO_URL ?? 'http://localhost:44866'}/umbraco/delivery/api/v2`;

/**
 * Document types rendered by the page route. The Settings tree (navigation, email templates) is not public,
 * and the Site Map page (/sitemap/) is the XML route in app/sitemap/route.ts.
 */
export const ROUTABLE = ['homePage', 'standardPage', 'blogLanding', 'blogEntry'];

async function api<T>(path: string): Promise<T | null> {
  const res = await fetch(`${API}${path}`, {
    headers: {
      'Api-Key': process.env.UMBRACO_API_KEY ?? '',
      'Accept-Language': 'en-GB',
    },
  });
  if (res.status === 404) return null;
  if (!res.ok) throw new Error(`Umbraco ${res.status} for ${path}`);
  return (await res.json()) as T;
}

function cached() {
  cacheLife('days');
  cacheTag('umbraco');
}

/** A page by its URL path, e.g. "/case-studies/lumai/". Top-level pickers are expanded. */
export async function getPage(path: string): Promise<ContentItem | null> {
  'use cache';
  cached();
  const item = await api<ContentItem>(`/content/item${encodeURI(path)}?expand=properties[$all]`);
  return item && ROUTABLE.includes(item.contentType) ? item : null;
}

/** All published items of a content type, in tree order. */
export async function getAll<T extends ContentItem = ContentItem>(contentType: string): Promise<T[]> {
  'use cache';
  cached();
  const res = await api<{ items: T[] }>(`/content?filter=contentType:${contentType}&sort=sortOrder:asc&take=100`);
  return res?.items ?? [];
}

/** Children of an item (by id or path), in sort order. */
export async function getChildren<T extends ContentItem = ContentItem>(idOrPath: string): Promise<T[]> {
  'use cache';
  cached();
  const res = await api<{ items: T[] }>(`/content?fetch=children:${encodeURI(idOrPath)}&sort=sortOrder:asc&take=100`);
  return res?.items ?? [];
}

/**
 * The header navigation: the items under Settings > Main Navigation, as in v8
 * (items marked "Mobile Only" were never shown there, so they are left out here too).
 */
export async function getMainNavigation(): Promise<NavLink[]> {
  'use cache';
  cached();
  const menus = await getAll('mainNavigation');
  const main = menus.find((m) => m.name === 'Main Navigation');
  if (!main) return [];
  const items = await getChildren<NavigationItem>(main.id);
  return items
    .filter((i) => !i.properties.mobileOnly)
    .map((i) => ({ label: i.properties.pageName || i.name, href: i.properties.pageLink?.[0]?.route.path ?? '' }))
    .filter((l) => l.href);
}

/** Every routable page path, for prerendering at build time. */
export async function getAllPaths(): Promise<string[]> {
  'use cache';
  cached();
  const lists = await Promise.all(ROUTABLE.map((t) => getAll(t)));
  return lists.flat().map((item) => item.route.path);
}
