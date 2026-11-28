'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { useEffect } from 'react';
import type { NavLink } from '@/lib/types';

/** The off-canvas menu that the header's menu button opens (v8 Partials/Main-Navigation.cshtml). */
export function Navigation({ links }: { links: NavLink[] }) {
  const pathname = usePathname();

  // Close the menu once a new page has opened. (Bootstrap's data-bs-dismiss can't be used on the links:
  // it cancels the click, which stops Next.js from navigating.)
  useEffect(() => {
    const menu = document.getElementById('offcanvasDarkNavbar');
    if (menu?.classList.contains('show')) {
      menu.querySelector<HTMLButtonElement>('.btn-close')?.click();
    }
  }, [pathname]);

  return (
    <div className="offcanvas offcanvas-start text-bg-primary navbar-dark" tabIndex={-1} id="offcanvasDarkNavbar" aria-labelledby="offcanvasDarkNavbarLabel">
      <div className="offcanvas-header">
        <button type="button" className="btn-close btn-close-white" data-bs-dismiss="offcanvas" aria-label="Close"></button>
      </div>
      <div className="offcanvas-body">
        <ul className="navbar-nav flex-grow-1 pe-3">
          {links.map((l) => (
            <li className="nav-item" key={l.href}>
              <Link className={`nav-link ${pathname === l.href ? 'active' : ''}`} href={l.href} style={{ margin: 0 }}>
                {l.label}
              </Link>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}
