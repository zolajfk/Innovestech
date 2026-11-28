import { minimumScore, recaptchaScore, sendEnquiryEmails, type Enquiry } from '@/lib/contact';

/**
 * Contact form endpoint (replaces the v8 ContactSurfaceController):
 * validate the fields, check reCAPTCHA v3, then send the two emails through Microsoft Graph.
 */
export async function POST(request: Request) {
  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return Response.json({ success: false, error: 'Invalid form data.' }, { status: 400 });
  }

  const field = (name: string, max: number) => String(form.get(name) ?? '').trim().slice(0, max);
  const enquiry: Enquiry = {
    firstName: field('firstName', 100),
    lastName: field('lastName', 100),
    email: field('email', 200),
    phone: field('phone', 50),
    message: field('message', 5000),
  };

  const missing = Object.entries(enquiry).filter(([, v]) => !v).map(([k]) => k);
  if (missing.length || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(enquiry.email)) {
    return Response.json({ success: false, error: 'Please fill in every field with a valid email address.' }, { status: 400 });
  }

  try {
    const ip = request.headers.get('x-forwarded-for')?.split(',')[0]?.trim();
    const score = await recaptchaScore(String(form.get('recaptchaToken') ?? ''), ip);
    if (score < minimumScore()) {
      // Same as v8: reject without saying why, so bots learn nothing.
      return Response.json({ success: false }, { status: 400 });
    }

    await sendEnquiryEmails(enquiry);
    return Response.json({ success: true });
  } catch (err) {
    console.error('Contact form failed:', err);
    return Response.json({ success: false }, { status: 500 });
  }
}
