'use client';

import Script from 'next/script';
import { useState } from 'react';

declare global {
  interface Window {
    grecaptcha?: { ready(cb: () => void): void; execute(siteKey: string, options: { action: string }): Promise<string> };
  }
}

const SITE_KEY = process.env.NEXT_PUBLIC_RECAPTCHA_SITE_KEY;

/** Gets a reCAPTCHA v3 token for the "submit" action, as the v8 form did. */
function recaptchaToken(): Promise<string> {
  return new Promise((resolve, reject) => {
    const g = window.grecaptcha;
    if (!SITE_KEY || !g) return reject(new Error('reCAPTCHA is not loaded'));
    g.ready(() => g.execute(SITE_KEY, { action: 'submit' }).then(resolve, reject));
  });
}

/**
 * The contact form (v8 Partials/Contact_Form.cshtml): same fields, layout and messages.
 * On submit it gets a reCAPTCHA token and posts everything to /api/contact/, which sends the two emails.
 */
export function ContactForm() {
  const [status, setStatus] = useState<'idle' | 'sending' | 'sent' | 'error'>('idle');

  async function submit(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const form = e.currentTarget;
    setStatus('sending');
    try {
      const data = new FormData(form);
      data.set('recaptchaToken', await recaptchaToken());
      const res = await fetch('/api/contact/', { method: 'POST', body: data });
      setStatus(res.ok ? 'sent' : 'error');
      if (res.ok) form.reset();
    } catch {
      setStatus('error');
    }
  }

  return (
    <>
      {SITE_KEY && <Script src={`https://www.google.com/recaptcha/api.js?render=${encodeURIComponent(SITE_KEY)}`} strategy="afterInteractive" />}
      <form id="contactForm" className="h-100 align-content-center" onSubmit={submit}>
        <div className="vstack gap-2 gap-md-3 py-4">
          <div className="row row-gap-2 m-0">
            <div className="col-md-6"><input className="form-control" name="firstName" placeholder="First Name" aria-label="First Name" maxLength={100} required /></div>
            <div className="col-md-6"><input className="form-control" name="lastName" placeholder="Last Name" aria-label="Last Name" maxLength={100} required /></div>
          </div>
          <div className="row row-gap-2 m-0">
            <div className="col-md-6"><input className="form-control" type="email" name="email" placeholder="Email Address" aria-label="Email Address" maxLength={200} required /></div>
            <div className="col-md-6"><input className="form-control" type="tel" name="phone" placeholder="Phone Number" aria-label="Phone Number" maxLength={50} required /></div>
          </div>
          <div className="row m-0">
            <div className="col-12"><textarea className="form-control" name="message" rows={4} placeholder="Message" aria-label="Message" maxLength={5000} required></textarea></div>
          </div>
          <div className="row m-0">
            <div className="col-12 vstack gap-2 gap-md-3">
              <button className="btn btn-success" type="submit" disabled={status === 'sending'}>
                <i className="fa fa-check me-2"></i>{status === 'sending' ? 'Sending…' : 'Submit'}
              </button>
              {status === 'sent' && (
                <div className="alert alert-success" role="status">Thank you for your contact request - a member of the team will be in touch with you</div>
              )}
              {status === 'error' && (
                <div className="alert alert-danger" role="alert">An error occurred, please try again.</div>
              )}
            </div>
          </div>
        </div>
      </form>
    </>
  );
}
