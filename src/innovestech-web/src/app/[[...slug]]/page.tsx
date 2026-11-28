import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { PageTemplate } from '@/components/templates';
import { mediaUrl } from '@/lib/format';
import { getAllPaths, getPage } from '@/lib/umbraco';

type Props = { params: Promise<{ slug?: string[] }> };

// Every CMS page is prerendered (generateStaticParams), so resolving the URL before rendering costs nothing
// and keeps proper 404 status codes for unknown URLs. Opt out of the streamed "instant shell" validation.
export const instant = false;

const toPath = (slug?: string[]) => (slug?.length ? `/${slug.join('/')}/` : '/');

/** Prerender every published Umbraco page at build time; new pages render on first visit. */
export async function generateStaticParams() {
  const paths = await getAllPaths();
  return paths.map((p) => ({ slug: p.split('/').filter(Boolean) }));
}

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const page = await getPage(toPath((await params).slug));
  if (!page) return {};
  const p = page.properties;
  const og = mediaUrl(p.opengraphImage);
  return {
    // v8: "<SEO title or page name> | InnovesTech"
    title: p.sEOTitle || page.name,
    description: p.sEODescription || undefined,
    robots: p.hideInXmlSitemap ? { index: false, follow: true } : undefined,
    openGraph: og ? { images: [og] } : undefined,
    alternates: { canonical: page.route.path },
  };
}

export default async function Page({ params }: Props) {
  const page = await getPage(toPath((await params).slug));
  if (!page) notFound();
  return <PageTemplate page={page} />;
}
