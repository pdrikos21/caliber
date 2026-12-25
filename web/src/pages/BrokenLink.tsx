import { PageHeading } from '../components/PageHeading';

/** The address of an invitation without its secret, usually because it was copied halfway. */
export function BrokenLink() {
  return (
    <PageHeading title="This link is incomplete">
      A part of it is missing. Copy the whole link from the message that you received, and open it again.
    </PageHeading>
  );
}
