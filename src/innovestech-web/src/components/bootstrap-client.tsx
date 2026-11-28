'use client';

import { useEffect } from 'react';

/**
 * Loads Bootstrap's JavaScript in the browser so the data-bs-* attributes (the off-canvas menu) work as in v8,
 * and keeps the page content below the fixed header, like the v8 LoadDelay() script did.
 */
export function BootstrapClient() {
  useEffect(() => {
    import('bootstrap/dist/js/bootstrap.bundle.min.js');

    const nav = document.getElementById('myNav');
    if (!nav) return;
    const pad = () => { document.body.style.paddingTop = `${nav.offsetHeight}px`; };
    pad();
    const observer = new ResizeObserver(pad);
    observer.observe(nav);
    return () => observer.disconnect();
  }, []);

  return null;
}
