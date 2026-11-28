import type { Metadata } from 'next';
import { Barlow, Lato, Montserrat } from 'next/font/google';
import { BootstrapClient } from '@/components/bootstrap-client';
import { GoogleAnalytics } from '@/components/google-analytics';
import { Navigation } from '@/components/navigation';
import { Footer, Header } from '@/components/site-chrome';
import { getMainNavigation } from '@/lib/umbraco';
import './globals.css';

// The v8 site loaded these from Google Fonts; next/font self-hosts them.
const barlow = Barlow({ subsets: ['latin'], weight: ['300', '400', '500', '600', '700', '800'], style: ['normal', 'italic'], variable: '--font-barlow', display: 'swap' });
const montserrat = Montserrat({ subsets: ['latin'], weight: ['700'], variable: '--font-montserrat', display: 'swap' });
const lato = Lato({ subsets: ['latin'], weight: ['300', '400', '700'], variable: '--font-lato', display: 'swap' });

export const metadata: Metadata = {
  metadataBase: new URL(process.env.SITE_URL ?? 'https://www.innovestech.co.uk'),
  // v8 titles were "<SEO title or page name> | InnovesTech"
  title: { default: 'InnovesTech', template: '%s | InnovesTech' },
  icons: {
    icon: [{ url: '/favicon-32x32.png', sizes: '32x32' }, { url: '/favicon-16x16.png', sizes: '16x16' }],
    apple: '/apple-touch-icon.png',
  },
  manifest: '/site.webmanifest',
};

export default async function RootLayout({ children }: { children: React.ReactNode }) {
  const links = await getMainNavigation();

  return (
    <html lang="en-GB" className={`${barlow.variable} ${montserrat.variable} ${lato.variable}`}>
      <body>
        <Navigation links={links} />
        <div className="home">
          <Header />
          <main>{children}</main>
        </div>
        <Footer />
        <BootstrapClient />
        <GoogleAnalytics />
      </body>
    </html>
  );
}
