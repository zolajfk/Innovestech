import Link from 'next/link';

export default function NotFound() {
  return (
    <div className="container py-5 text-center">
      <h1>Page not found</h1>
      <p className="mt-3">Sorry, we couldn&apos;t find that page.</p>
      <Link className="btn btn-secondary mt-3" href="/">Back to home</Link>
    </div>
  );
}
