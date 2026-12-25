import { Link } from 'react-router';

import { PageHeading } from '../components/PageHeading';

/** Shown for any unknown address. It offers the way back instead of a dead end. */
export function NotFoundPage() {
  return (
    <>
      <PageHeading title="This page does not exist">Check the address, or go back to the start.</PageHeading>
      <Link to="/" className="mt-6 inline-block text-action underline underline-offset-4">
        Go to the start page
      </Link>
    </>
  );
}
