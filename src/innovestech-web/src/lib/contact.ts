import 'server-only';
import { ADMIN_EMAIL_HTML } from '@/emails/admin-email';
import { CLIENT_EMAIL_HTML } from '@/emails/client-email';

/*
 * Server-side contact form handling, ported from the v8 ContactSurfaceController + SendEmails + RecaptchaVerifier.
 * All settings come from environment variables (.env.local locally, the server's environment in production):
 *
 *   RECAPTCHA_SECRET_KEY, RECAPTCHA_MIN_SCORE (default 0.5)
 *   GRAPH_TENANT_ID, GRAPH_CLIENT_ID, GRAPH_CLIENT_SECRET
 *   EMAIL_SENDER, EMAIL_ADMIN_RECIPIENT
 */

export type Enquiry = {
  firstName: string;
  lastName: string;
  email: string;
  phone: string;
  message: string;
};

function setting(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Contact form: environment variable ${name} is not set.`);
  return value;
}

// ------------------------------------------------------------------ reCAPTCHA v3

/** Checks the reCAPTCHA token with Google (POST, so the secret is not in a URL). Returns the score, 0 if invalid. */
export async function recaptchaScore(token: string, remoteIp?: string | null): Promise<number> {
  if (!token) return 0;
  const body = new URLSearchParams({ secret: setting('RECAPTCHA_SECRET_KEY'), response: token });
  if (remoteIp) body.set('remoteip', remoteIp);

  const res = await fetch('https://www.google.com/recaptcha/api/siteverify', { method: 'POST', body, cache: 'no-store' });
  if (!res.ok) throw new Error(`reCAPTCHA verify failed: HTTP ${res.status}`);
  const result = (await res.json()) as { success: boolean; score?: number; action?: string; hostname?: string; 'error-codes'?: string[] };
  if (!result.success || result.action !== 'submit' || (result.score ?? 0) < minimumScore()) {
    // Logged (no personal data) so a rejected enquiry can be diagnosed, e.g. a domain missing from the reCAPTCHA key.
    console.warn('Contact form: reCAPTCHA rejected', {
      success: result.success, score: result.score, action: result.action, hostname: result.hostname, errors: result['error-codes'],
    });
  }
  if (!result.success || result.action !== 'submit') return 0;
  return result.score ?? 0;
}

export function minimumScore(): number {
  const value = Number(process.env.RECAPTCHA_MIN_SCORE ?? '0.5');
  return Number.isFinite(value) ? value : 0.5;
}

// ------------------------------------------------------------------ Microsoft Graph email

let cachedToken: { value: string; expires: number } | null = null;

/** App-only Graph token (client credentials), reused until shortly before it expires. */
async function graphToken(): Promise<string> {
  if (cachedToken && cachedToken.expires > Date.now() + 60_000) return cachedToken.value;

  const res = await fetch(`https://login.microsoftonline.com/${encodeURIComponent(setting('GRAPH_TENANT_ID'))}/oauth2/v2.0/token`, {
    method: 'POST',
    body: new URLSearchParams({
      client_id: setting('GRAPH_CLIENT_ID'),
      client_secret: setting('GRAPH_CLIENT_SECRET'),
      scope: 'https://graph.microsoft.com/.default',
      grant_type: 'client_credentials',
    }),
    cache: 'no-store',
  });
  if (!res.ok) throw new Error(`Graph token request failed: HTTP ${res.status} ${await res.text()}`);
  const json = (await res.json()) as { access_token: string; expires_in: number };
  cachedToken = { value: json.access_token, expires: Date.now() + json.expires_in * 1000 };
  return cachedToken.value;
}

async function sendMail(to: string, subject: string, html: string): Promise<void> {
  const sender = setting('EMAIL_SENDER');
  const res = await fetch(`https://graph.microsoft.com/v1.0/users/${encodeURIComponent(sender)}/sendMail`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${await graphToken()}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({
      message: {
        subject,
        body: { contentType: 'HTML', content: html },
        toRecipients: [{ emailAddress: { address: to } }],
      },
    }),
    cache: 'no-store',
  });
  if (!res.ok) throw new Error(`Graph sendMail to ${to} failed: HTTP ${res.status} ${await res.text()}`);
}

// ------------------------------------------------------------------ the two emails

const escapeHtml = (s: string) =>
  s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#39;');

/** Fills the v8 template placeholders. Values are HTML-escaped (v8 inserted them as-is). */
function fill(template: string, e: Enquiry): string {
  const now = new Date();
  const date = new Intl.DateTimeFormat('en-GB', { timeZone: 'Europe/London', weekday: 'long', day: '2-digit', month: 'long', year: 'numeric' }).format(now);
  const time = new Intl.DateTimeFormat('en-GB', { timeZone: 'Europe/London', hour: '2-digit', minute: '2-digit', hour12: false }).format(now);
  const values: Record<string, string> = {
    FirstName: e.firstName,
    LastName: e.lastName,
    Email: e.email,
    Phone: e.phone,
    // Keep the enquirer's line breaks
    Message: escapeHtml(e.message).replace(/\r?\n/g, '<br>'),
    Year: String(now.getFullYear()),
    LongDateTime: `${date} at ${time}`,
  };
  return template.replace(/\{(FirstName|LastName|Email|Phone|Message|Year|LongDateTime)\}/g, (_, key: string) =>
    key === 'Message' ? values[key] : escapeHtml(values[key]));
}

/** Sends the same two emails as v8: the enquiry to Innovestech, and a confirmation to the enquirer. */
export async function sendEnquiryEmails(e: Enquiry): Promise<void> {
  await sendMail(setting('EMAIL_ADMIN_RECIPIENT'), 'New Website Contact', fill(ADMIN_EMAIL_HTML, e));
  await sendMail(e.email, 'Innovestech Contact', fill(CLIENT_EMAIL_HTML, e));
}
