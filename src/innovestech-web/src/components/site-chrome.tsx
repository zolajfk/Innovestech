import { cacheLife } from 'next/cache';
import Link from 'next/link';

// The header and footer around every page, ported from the v8 Partials/Header.cshtml and Footer.cshtml.
// The contact details were fixed text in v8 too.

export const CONTACT_EMAIL = 'hello@innovestech.co.uk';
const PHONE_DISPLAY = '+44 (0) 7925 612 139';
const PHONE_LINK = '+447925612139';
const LINKEDIN = 'https://www.linkedin.com/company/innovestech';

function GoldRule({ circle }: { circle: 'start' | 'end' }) {
  const dot = <div className={`col-auto ${circle === 'start' ? 'pe-0' : 'ps-0'}`}><i className="fa-circle fa-regular text-warning"></i></div>;
  const line = <div className={`col ${circle === 'start' ? 'ps-0' : 'pe-0'}`}><hr className="border-warning opacity-100" /></div>;
  return <div className="col-12 m-0 p-0 row hstack">{circle === 'start' ? <>{dot}{line}</> : <>{line}{dot}</>}</div>;
}

export function Header() {
  return (
    <header>
      <nav className="navbar navbar-brand bg-white fixed-top p-0 m-0" id="myNav">
        <div className="container-fluid justify-content-md-start mb-2">
          <div className="col-4 p-0 m-0">
            <div className="hstack">
              <button className="border-0 me-2 navbar-toggler" type="button" data-bs-toggle="offcanvas" data-bs-target="#offcanvasDarkNavbar" aria-controls="offcanvasDarkNavbar" aria-label="Toggle navigation">
                <span className="navbar-toggler-icon"></span>
              </button>
            </div>
          </div>
          <div className="col-8 col-md-4 d-flex mb-2 mb-md-0">
            <Link className="navbar-brand border-0 ms-auto me-0 me-md-auto" href="/">
              {/* eslint-disable-next-line @next/next/no-img-element */}
              <img alt="Innovestech Logo" src="/images/innovestech-secondary.png" height={55} />
            </Link>
          </div>
          <div className="col-4 d-md-none"></div>
          <div className="ms-md-auto my-md-0 col-12 col-md-4 d-flex justify-content-around">
            <div className="col-12 col-md-auto d-flex ms-auto">
              <div className="badge rounded-pill text-bg-secondary text-white mx-auto mx-md-0"><a className="text-decoration-none" href={`mailto:${CONTACT_EMAIL}`}>{CONTACT_EMAIL}</a></div>
              <div className="badge rounded-pill text-bg-secondary text-white mx-auto me-md-0 ms-md-2"><a className="text-decoration-none" href={`tel:${PHONE_LINK}`}>{PHONE_DISPLAY}</a></div>
            </div>
          </div>
        </div>
        <GoldRule circle="start" />
      </nav>
    </header>
  );
}

/** Cached for a day, so pages can still be prerendered (Next.js does not allow a bare new Date() there). */
async function currentYear() {
  'use cache';
  cacheLife('days');
  return new Date().getFullYear();
}

export async function Footer() {
  const year = await currentYear();
  return (
    <footer className="text-bg-primary mt-2">
      <div className="container pt-4">
        <div className="col-12 col-md-10 p-0 m-0 row">
          <div className="col-md-3">
            <div className="col-md-6 p-0 m-0">
              {/* eslint-disable-next-line @next/next/no-img-element */}
              <img alt="" src="/images/innovestech-white.png" height={66} />
            </div>
          </div>
          <div className="col-md-3 my-3 my-md-0">
            <div className="vstack gap-1">
              <b className="mb-2">CONTACT</b>
            </div>
            <div className="hstack gap-2">
              <a className="text-white text-decoration-none" target="_blank" rel="noreferrer" href={`mailto:${CONTACT_EMAIL}`}><i className="fa fa-envelope"></i>&nbsp;{CONTACT_EMAIL}</a>
            </div>
          </div>
          <div className="col-md-3">
            <div className="vstack">
              <b className="footer-subheader mb-2">FOLLOW US</b>
              <a className="text-white text-decoration-none" target="_blank" rel="noreferrer" href={LINKEDIN}><i className="fa-brands fa-linkedin"></i>&nbsp;Innovestech</a>
            </div>
          </div>
        </div>
      </div>
      <GoldRule circle="end" />
      <div className="col-md-12 m-0 row text-bg-primary">
        <p className="text-center mb-3">© 2025{year > 2025 ? ` - ${year}` : ''} Innovestech</p>
      </div>
    </footer>
  );
}
