import { revalidateTag } from 'next/cache';

/**
 * Called by an Umbraco webhook (Content Published / Unpublished / Deleted).
 * Umbraco must send the header  x-innovestech-secret: <REVALIDATE_SECRET>.
 */
export async function POST(request: Request) {
  const secret = process.env.REVALIDATE_SECRET;
  if (!secret || request.headers.get('x-innovestech-secret') !== secret) {
    return Response.json({ ok: false }, { status: 401 });
  }
  // expire: 0 → the next visitor gets fresh content rather than the previous version.
  revalidateTag('umbraco', { expire: 0 });
  return Response.json({ ok: true, revalidated: 'umbraco' });
}
