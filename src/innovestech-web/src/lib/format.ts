import type { Media } from './types';

// Pure helpers, safe for both server and client components.

// Where /media/... files are served from. Locally that is the CMS, so no .env file is needed to get started.
const MEDIA_BASE = process.env.NEXT_PUBLIC_MEDIA_URL ?? (process.env.NODE_ENV === 'development' ? 'http://localhost:44866' : '');

/** The URL of the first item of a media picker value, with the CMS address in front. */
export function mediaUrl(media: Media[] | Media | null | undefined, query = ''): string | null {
  const m = Array.isArray(media) ? media[0] : media;
  if (!m?.url) return null;
  const url = m.url.startsWith('http') ? m.url : `${MEDIA_BASE}${m.url}`;
  return query ? `${url}?${query}` : url;
}

/** First value of an Umbraco dropdown (the Delivery API returns a string for single-select dropdowns). */
export function choice(value: string | string[] | null | undefined): string | null {
  if (Array.isArray(value)) return value[0] ?? null;
  return value ?? null;
}
