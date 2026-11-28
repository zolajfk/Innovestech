import { Fragment } from 'react';
import type { Element, RichText as RichTextValue } from '@/lib/types';
import { choice } from '@/lib/format';

/**
 * Renders an Umbraco rich text value. The HTML is output as-is (it keeps the v8 classes and inline styles);
 * the <umb-rte-block> placeholders are replaced by the Icon and Button blocks that took over from the
 * v8 InsertIcon / InsertButton macros.
 *
 * The HTML pieces use display:contents so they sit directly in the parent's layout, as the v8 output did
 * (Text Blocks use flex "vstack" alignment on their children).
 */
export function RichText({ value }: { value: RichTextValue | undefined }) {
  if (!value?.markup) return null;

  const blocks = new Map((value.blocks ?? []).map((b) => [b.content.id, b.content]));
  const parts = value.markup.split(/<umb-rte-block(?:-inline)?\s+data-content-id="([^"]+)"[^>]*>(?:<!--Umbraco-Block-->)?<\/umb-rte-block(?:-inline)?>/);

  return (
    <>
      {parts.map((part, i) => {
        if (i % 2 === 1) {
          const block = blocks.get(part);
          return block ? <RichTextBlock key={i} block={block} /> : null;
        }
        return part.trim() ? <div key={i} style={{ display: 'contents' }} dangerouslySetInnerHTML={{ __html: part }} /> : <Fragment key={i} />;
      })}
    </>
  );
}

// v8 Insert Button macro: colour -> Bootstrap button class
const BUTTON_CLASSES: Record<string, string> = {
  white: 'btn btn-light',
  darkblue: 'btn btn-primary',
  earthgold: 'btn btn-secondary',
  mossgreen: 'btn btn-success',
};

function RichTextBlock({ block }: { block: Element }) {
  const p = block.properties;
  switch (block.contentType) {
    case 'iconBlock':
      // Same markup as the v8 Insert Icon macro
      return <i className={`${p.iconClass} fa-${choice(p.iconSize) ?? ''} my-1`}></i>;

    case 'buttonBlock': {
      const href = p.buttonLink?.[0]?.route?.path;
      if (!href) return null;
      const css = BUTTON_CLASSES[(choice(p.buttonColour) ?? '').toLowerCase()] ?? 'btn btn-light';
      return (
        <a className={css} href={href}>
          {p.buttonText}
          {p.showArrow && <> <i className="fa fa-arrow-right"></i></>}
        </a>
      );
    }

    default:
      return null;
  }
}
