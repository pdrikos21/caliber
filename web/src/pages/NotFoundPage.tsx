import { Link } from 'react-router';

/** Shown for any unknown address. It offers the way back instead of a dead end. */
export function NotFoundPage() {
  return (
    <>
      <h1 className="text-3xl font-semibold tracking-tight">This page does not exist</h1>
      <p className="mt-3 text-muted">Check the address, or go back to the start.</p>
      <Link to="/" className="mt-6 inline-block text-action underline underline-offset-4">
        Open the runner trial
      </Link>
    </>
  );
}
