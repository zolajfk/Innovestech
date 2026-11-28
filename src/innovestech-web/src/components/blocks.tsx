import type { Block, BlockList as BlockListValue, ContentItem, Element } from '@/lib/types';
import { choice } from '@/lib/format';
import { cropFromChoice } from '@/lib/media';
import { getAll } from '@/lib/umbraco';
import { CmsImage } from './cms-image';
import { ContactForm } from './contact-form';
import { RichText } from './rich-text';

/*
 * The page blocks, ported from the v8 Views/Partials/BlockList/Components/*.cshtml.
 * The class names are the same as v8 so the existing CSS applies unchanged.
 */

/** v8 BlockList/Default.cshtml */
export function BlockList({ value }: { value: BlockListValue | undefined }) {
  if (!value?.items?.length) return null;
  return (
    <div className="umb-block-list">
      <div className="col-12 p-0 m-0 row">
        {value.items.map((block) => <BlockItem key={block.content.id} block={block} />)}
      </div>
    </div>
  );
}

function BlockItem({ block }: { block: Block }) {
  const c = block.content;
  switch (c.contentType) {
    case 'textBlock': return <TextBlock block={c} />;
    case 'imageBlock': return <ImageBlock block={c} />;
    case 'testimonialBlock': return <TestimonialBlock block={c} />;
    case 'caseStudiesBlock': return <CaseStudiesBlock block={c} />;
    case 'contactBlock': return <ContactBlock block={c} />;
    default: return null;
  }
}

// ------------------------------------------------------------------ shared lookups (as in v8)

const WIDTHS: Record<string, string> = {
  '25%': 'col-12 col-md-3',
  '33%': 'col-12 col-md-4',
  '50%': 'col-12 col-md-6',
  '66%': 'col-12 col-md-8',
  '75%': 'col-12 col-md-9',
};
const width = (value: string | null | undefined) => WIDTHS[choice(value) ?? ''] ?? 'col-12';

const STYLES: Record<string, string> = {
  'FOREST GREEN': 'text-bg-primary',
  'EARTH GOLD': 'text-bg-secondary',
  'MOSS GREEN': 'text-bg-success',
  'AGED RED': 'text-bg-danger',
  'WHITE': 'text-bg-white',
  'GREY': 'text-bg-light',
};
const style = (value: string | null | undefined) => STYLES[(choice(value) ?? '').toUpperCase()] ?? '';

const ALIGNMENTS: Record<string, string> = {
  LEFT: 'vstack align-items-start',
  CENTER: 'vstack align-items-center',
  RIGHT: 'vstack align-items-end',
};
const alignment = (value: string | null | undefined) => ALIGNMENTS[(choice(value) ?? '').toUpperCase()] ?? '';

const cx = (...classes: (string | false | null | undefined)[]) => classes.filter(Boolean).join(' ');

// ------------------------------------------------------------------ Text Block

function TextBlock({ block }: { block: Element }) {
  const p = block.properties;
  const outer = cx(width(p.blockWidth), style(p.styleUsed), alignment(p.alignContent), 'py-2 py-md-3');
  const text = <RichText value={p.text} />;

  switch (choice(p.subStyle)) {
    case 'Ticks':
      return (
        <div className={outer}>
          <div className="col-12 m-0 p-0 row">
            <div className="col-3 m-0 p-0 text-end"><i className="fa fa-check-circle fa-2x text-secondary"></i>&nbsp;&nbsp;</div>
            <div className="col-9 m-0 p-0">{text}</div>
          </div>
        </div>
      );
    case 'Gold Edge':
      return (
        <div className={outer}>
          <div className="col-12 m-0 p-0 row">
            <div className="col-md-2 m-0 p-0 text-end">&nbsp;&nbsp;</div>
            <div className="col-md-8 m-0 p-2 border border-dark-subtle rounded-2"><br />{text}<br /></div>
            <div className="col-md-2 m-0 p-0 text-end">&nbsp;&nbsp;</div>
          </div>
        </div>
      );
    case 'Shadow Box':
      return (
        <div className={outer}>
          <div className="col-12 m-0 p-0 row">
            <div className="col-md-2 m-0 p-0 text-end">&nbsp;&nbsp;</div>
            <div className={cx('col-md-8 m-0 p-2 border border-dark-subtle rounded-2 bg-white', alignment(p.alignContent))}><br />{text}<br /></div>
            <div className="col-md-2 m-0 p-0 text-end">&nbsp;&nbsp;</div>
          </div>
        </div>
      );
    default:
      return <div className={outer}>{text}</div>;
  }
}

// ------------------------------------------------------------------ Image Block

function ImageBlock({ block }: { block: Element }) {
  const p = block.properties;
  return (
    <div className={cx(width(p.blockWidth), 'd-flex justify-content-center py-3')}>
      {p.myImage?.length
        ? <CmsImage media={p.myImage} crop={cropFromChoice(p.imageCrop)} className="img-fluid" style={{ height: 'auto' }} />
        : <p>No image available</p>}
    </div>
  );
}

// ------------------------------------------------------------------ Testimonial Block

function TestimonialBlock({ block }: { block: Element }) {
  const p = block.properties;
  return (
    <div className={cx(width(p.blockWidth), style(p.styleUsed), alignment(p.alignContent), 'text-center py-3')}>
      <div className="container">
        <p className="fs-4">
          <i className="fa fa-quote-left align-top me-2 text-secondary"></i>
          <span className="fs-2">{p.text}</span>
          <i className="fa fa-quote-right align-bottom ms-2 text-secondary"></i>
        </p>
        <span className="text-secondary">- {p.quotee}</span>
      </div>
    </div>
  );
}

// ------------------------------------------------------------------ Case Studies Block

/**
 * v8 used a jQuery bxSlider "ticker" of 200x200 logos. This is the same continuous scroll in CSS:
 * the list is shown twice and slides left by half its width, so it loops seamlessly.
 */
async function CaseStudiesBlock({ block }: { block: Element }) {
  const p = block.properties;
  const picked: ContentItem[] = p.caseStudies ?? [];
  // Pickers inside blocks aren't expanded, so look the case studies up for their header images.
  const all = await getAll('blogEntry');
  const byId = new Map(all.map((c) => [c.id, c]));
  const items = picked.map((c) => byId.get(c.id)).filter((c): c is ContentItem => !!c);
  if (!items.length) return null;

  const slide = (c: ContentItem, copy: number) => (
    <li key={`${copy}-${c.id}`} aria-hidden={copy > 0 || undefined}>
      <a href={c.route.path} tabIndex={copy > 0 ? -1 : undefined}>
        <CmsImage media={c.properties.headerImage} crop="slider" alt={copy > 0 ? '' : c.name} sizes="200px" />
      </a>
    </li>
  );

  return (
    <div className={width(p.blockWidth)}>
      <div className="case-study-ticker" style={{ ['--ticker-duration' as string]: `${items.length * 5}s` }}>
        <ul>
          {items.map((c) => slide(c, 0))}
          {items.map((c) => slide(c, 1))}
        </ul>
      </div>
    </div>
  );
}

// ------------------------------------------------------------------ Contact Block

const CONTACT_STYLES: Record<string, string> = {
  WHITE: 'bg-white',
  GREY: 'text-bg-light',
};
const CONTACT_WIDTHS: Record<string, string> = {
  '25%': 'col-12 col-md-3 p-0 m-0',
  '33%': 'col-12 col-md-4 p-0 m-0',
  '50%': 'col-12 col-md-6 p-0',
  '66%': 'col-12 col-md-8 p-0 m-0',
  '75%': 'col-12 col-md-9 p-0 m-0',
};

function ContactBlock({ block }: { block: Element }) {
  const p = block.properties;
  return (
    <div className={CONTACT_WIDTHS[choice(p.blockWidth) ?? ''] ?? 'col-12 p-0'}>
      <div className={cx(CONTACT_STYLES[(choice(p.styleUsed) ?? '').toUpperCase()], 'h-100')}>
        <RichText value={p.text} />
        <ContactForm />
      </div>
    </div>
  );
}
