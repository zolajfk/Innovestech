import type { Media } from './types';

/**
 * The crops the v8 site used (from its global Image Cropper data type). v8 asked Umbraco for cropped files
 * (?anchor=center&mode=crop&width=900&height=500). Here Next.js resizes the original from the CMS and the
 * browser crops it to the same size with object-fit, centred on the editor's focal point if one is set.
 */
export const CROPS = {
  small: { width: 700, height: 400 },   // v8 "small_Image"
  medium: { width: 900, height: 500 },  // v8 "mediumImage"
  large: { width: 1100, height: 600 },  // v8 "largeImage"
  square: { width: 500, height: 500 },  // v8 "squareImage"
  slider: { width: 200, height: 200 },  // v8 "sliderImage"
} as const;

export type CropName = keyof typeof CROPS;

/** Maps the Image Crop dropdown ("Small", "Medium", ...) to a crop; v8 defaulted to medium. */
export function cropFromChoice(choice: string | null | undefined, fallback: CropName = 'medium'): CropName {
  const key = (choice ?? '').toLowerCase() as CropName;
  return key in CROPS ? key : fallback;
}

export function firstMedia(media: Media[] | Media | null | undefined): Media | null {
  return (Array.isArray(media) ? media[0] : media) ?? null;
}

/** CSS object-position for the editor's focal point (centre when none is set, as v8's anchor=center). */
export function focalPosition(media: Media | null): string {
  const f = media?.focalPoint;
  return f ? `${(f.left * 100).toFixed(1)}% ${(f.top * 100).toFixed(1)}%` : 'center';
}
