import type { NextConfig } from "next";
import redirects from "./src/redirects.json";

// Where /media/... images come from (the CMS). Locally that is the CMS dev server.
const mediaBase = new URL(
  process.env.NEXT_PUBLIC_MEDIA_URL ?? (process.env.NODE_ENV === "development" ? "http://localhost:44866" : "https://www.innovestech.co.uk"),
);
const mediaIsLocal = ["localhost", "127.0.0.1", "::1"].includes(mediaBase.hostname);

const nextConfig: NextConfig = {
  // Self-contained server bundle for running as a Windows service behind IIS (same as the Zola site).
  output: "standalone",
  cacheComponents: true,
  partialPrefetching: true,
  poweredByHeader: false,
  trailingSlash: true, // matches Umbraco's URLs, e.g. /case-studies/lumai/

  images: {
    // Only images from the CMS media folder can be resized; everything else is refused.
    remotePatterns: [
      {
        protocol: mediaBase.protocol.replace(":", "") as "http" | "https",
        hostname: mediaBase.hostname,
        port: mediaBase.port,
        pathname: "/media/**",
      },
    ],
    // Needed when the CMS is on this machine (development, or the CMS on the same server). Safe here because
    // remotePatterns limits it to the CMS /media/ folder.
    dangerouslyAllowLocalIP: mediaIsLocal,
  },

  // Old v8 URLs that still have links pointing at them (exported by the Umbraco 17 importer).
  async redirects() {
    return redirects;
  },
};

export default nextConfig;
