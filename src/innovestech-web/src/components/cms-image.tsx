import Image from 'next/image';
import { mediaUrl } from '@/lib/format';
import { CROPS, type CropName, firstMedia, focalPosition } from '@/lib/media';
import type { Media } from '@/lib/types';

type Common = {
  media: Media[] | Media | null | undefined;
  className?: string;
  alt?: string;
  /** Tells the browser how wide the image is shown, so it downloads a suitable size. */
  sizes?: string;
  style?: React.CSSProperties;
};

/**
 * An image from the Umbraco media library, resized by Next.js (WebP/AVIF, several widths).
 * With `crop`, it is shown at that v8 crop size and cropped around the focal point.
 */
export function CmsImage({ media, crop, className, alt, sizes, style }: Common & { crop?: CropName }) {
  const m = firstMedia(media);
  const src = mediaUrl(m);
  if (!m || !src) return null;

  const { width, height } = crop ? CROPS[crop] : { width: m.width ?? 1200, height: m.height ?? 800 };
  return (
    <Image
      src={src}
      width={width}
      height={height}
      alt={alt ?? m.name ?? ''}
      className={className}
      sizes={sizes ?? `(min-width: ${width}px) ${width}px, 100vw`}
      // aspectRatio keeps the crop shape even when CSS (img-fluid) lets the height follow the width
      style={{ objectFit: 'cover', objectPosition: focalPosition(m), ...(crop ? { aspectRatio: `${width} / ${height}` } : {}), ...style }}
    />
  );
}
