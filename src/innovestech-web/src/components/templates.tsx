import Link from 'next/link';
import type { ContentItem } from '@/lib/types';
import { choice } from '@/lib/format';
import { getChildren } from '@/lib/umbraco';
import { BlockList } from './blocks';
import { CmsImage } from './cms-image';
import { RichText } from './rich-text';

/** Picks the page template from the Umbraco document type (v8 Views/*.cshtml). */
export async function PageTemplate({ page }: { page: ContentItem }) {
  switch (page.contentType) {
    case 'homePage':
    case 'standardPage':
      return <BlockList value={page.properties.pageBlocks} />;
    case 'blogLanding':
      return <BlogLanding page={page} />;
    case 'blogEntry':
      return <BlogEntry page={page} />;
    default:
      return null;
  }
}

// ------------------------------------------------------------------ Case Studies landing (v8 BlogLanding.cshtml)

const LANDING_STYLES: Record<string, string> = { WHITE: 'bg-white', GREY: 'bg-grey', 'LIGHT GREY': 'bg-light-grey' };

async function BlogLanding({ page }: { page: ContentItem }) {
  const p = page.properties;
  const entries = (await getChildren(page.id)).filter((c) => c.contentType === 'blogEntry' && !c.properties.umbracoNaviHide);
  const background = LANDING_STYLES[(choice(p.styleUsed) ?? '').toUpperCase()] ?? '';
  const direction = (choice(p.flexDirection) ?? '').toUpperCase() === 'ROW' ? 'row' : 'flex-column';

  return (
    <>
      <BlockList value={p.pageBlocks} />
      <div className={`col-12 p-0 m-0 blog row-gap-2 ${background} ${direction}`}>
        {entries.map((entry) => {
          return (
            <div className="col-12 col-md-3" key={entry.id}>
              <div className="vstack gap-2">
                <a href={entry.route.path}>
                  <CmsImage media={entry.properties.headerImage} alt={entry.name} className="img-fluid img-thumbnail rounded-4 w-100 object-fit-cover"
                    sizes="(min-width: 768px) 25vw, 100vw" style={{ height: 300 }} />
                </a>
                <h3 className="px-2">{entry.name}</h3>
                <p>{entry.properties.companySynopsis}</p>
                <div className="px-2 mb-5">
                  <a className="link-underline link-underline-opacity-0 link-underline-opacity-100-hover text-secondary" href={entry.route.path}>Read more <i className="fa fa-arrow-right"></i></a>
                </div>
              </div>
            </div>
          );
        })}
      </div>
      <BlockList value={p.secondaryBlocks} />
    </>
  );
}

// ------------------------------------------------------------------ Case study (v8 BlogEntry.cshtml)

function BlogEntry({ page }: { page: ContentItem }) {
  const p = page.properties;

  return (
    <>
      <BlockList value={p.pageBlocks} />

      <div className="col-12 text-bg-light vstack align-items-center py-2 py-md-3">
        <div className="col-12 p-0 m-0 row mb-3">
          <div className="col-md-2"></div>
          <div className="col-md-8 align-item-start">
            <Link className="text-secondary" href="/case-studies/">Back to all case studies</Link>
          </div>
          <div className="col-2"></div>
        </div>
        <div className="col-12 row">
          <div className="col-md-2"></div>
          <div className="col-md-8">
            <div className="col-12 row">
              <div className="col-12 col-md-3 p-0 m-0 vstack align-items-center align-items-md-start">
                <CmsImage media={p.headerImage} crop="slider" className="rounded-2" alt={page.name} sizes="200px" />
              </div>
              <div className="col-12 col-md-9 p-0 m-0 p-lg-5 vstack align-items-center align-items-md-start">
                <h1>{page.name}</h1>
                <h2 className="vstack align-items-center align-items-md-start">{p.companySynopsis}</h2>
              </div>
            </div>
          </div>
          <div className="col-2"></div>
        </div>
      </div>

      <div className="col-12 text-bg-white vstack align-items-center py-2 py-md-3">
        <div className="col-12 m-0 p-0 row">
          <div className="col-md-2 m-0 p-0 text-end">&nbsp;&nbsp;</div>
          <div className="col-md-8 m-0 p-5 border border-dark-subtle rounded-2 bg-white vstack align-items-center align-items-md-start">
            <h3 className="text-secondary"><i className="fa-solid fa-print fa-1x"></i> What do {page.name} do?</h3>
            <RichText value={p.whatDoTheyDo} />
          </div>
          <div className="col-md-2 m-0 p-0 text-end">&nbsp;&nbsp;</div>
        </div>
      </div>

      <div className="col-12 text-bg-white vstack align-items-center py-2 py-md-3">
        <div className="col-12 m-0 p-0 row">
          <div className="col-md-2 d-none d-md-block m-0 p-0 text-end">&nbsp;&nbsp;</div>
          <div className="col-12 col-md-8 m-0 p-5 shadow-lg rounded-2 text-bg-primary vstack align-items-center align-items-md-start">
            <h3><i className="fa-solid fa-handshake-angle fa-1x"></i> How do Innovestech help?</h3>
            <RichText value={p.howDoWeHelp} />
          </div>
          <div className="col-md-2 d-none d-md-block m-0 p-0 text-end">&nbsp;&nbsp;</div>
        </div>
      </div>

      <div className="col-12 text-bg-secondary vstack align-items-center py-2 py-md-3">
        <h3>Ready to achieve similar results?</h3>
        <p>Let&apos;s discuss how Innovestech can help your organisation reach its full potential</p>
        <Link className="btn btn-white" href="/contact-innovestech/">Get in touch</Link>
      </div>

      <div className="col-12 text-bg-white vstack align-items-center py-2 py-md-3">
        <h3 className="text-primary">Explore more success stories</h3>
        <Link className="text-secondary" href="/case-studies/">View all case studies</Link>
      </div>
    </>
  );
}
