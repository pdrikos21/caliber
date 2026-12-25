import { useSession } from '../session/session';
import { Button } from './Button';
import { PageHeading } from './PageHeading';

/** Shown instead of a page until we know who is signed in. */
export function SessionPending({ status }: { status: 'loading' | 'unreachable' }) {
  const { restore } = useSession();
  if (status === 'loading') {
    // Usually gone after a moment, so it is quiet and moves nothing.
    return <p className="text-muted">Opening Caliber.</p>;
  }
  return (
    <>
      <PageHeading title="Caliber cannot be reached">
        The page works, but the server behind it does not answer. Check that it is running.
      </PageHeading>
      <div className="mt-6">
        <Button onClick={restore}>Try again</Button>
      </div>
    </>
  );
}
