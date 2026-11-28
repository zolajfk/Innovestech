// Shapes returned by the Umbraco Content Delivery API (v2).

/** Property bag of a block or page whose shape depends on its Umbraco content type. */
// eslint-disable-next-line @typescript-eslint/no-explicit-any
export type CmsProps = Record<string, any>;

export type Route = { path: string };

export type Media = {
  id: string;
  name: string;
  url: string;
  width?: number | null;
  height?: number | null;
  focalPoint?: { left: number; top: number } | null;
  crops?: { alias: string; width: number; height: number }[] | null;
};

export type Element<P = CmsProps> = {
  id: string;
  contentType: string;
  properties: P;
};

/** A rich text value: HTML with <umb-rte-block data-content-id="…"> placeholders for its blocks. */
export type RichText = {
  markup: string;
  blocks?: { content: Element; settings: Element | null }[] | null;
} | null;

export type Block = { content: Element; settings: Element | null };

export type BlockList = { items: Block[] } | null;

export type ContentItem<P = CmsProps> = {
  id: string;
  contentType: string;
  name: string;
  route: Route;
  createDate?: string;
  updateDate?: string;
  properties: P;
};

export type NavigationItem = ContentItem<{
  pageName: string | null;
  pageLink: ContentItem[] | null;
  subPages: ContentItem[] | null;
  mobileOnly: boolean | null;
  desktopOnly: boolean | null;
}>;

/** A link in the header navigation, ready to render. */
export type NavLink = { label: string; href: string };
