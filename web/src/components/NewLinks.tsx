import { CopyField } from './CopyField';

/** A link that was created during this visit. */
export interface NewLink {
  /** The invitation that it belongs to. */
  id: string;
  email: string;
  link: string;
}

/** The links of new invitations. The server only keeps a fingerprint, so this is the only copy. */
export function NewLinks({ links }: { links: NewLink[] }) {
  return (
    <section aria-label="New links" className="mt-8 grid max-w-3xl gap-4 border-l-4 border-accepted bg-surface px-4 py-3">
      <p>
        Caliber does not send emails, so send each link yourself. It is shown only now. If it gets lost, withdraw the
        invitation and create a new one.
      </p>
      {links.map(({ id, email, link }) => (
        <CopyField key={id} label={`Link for ${email}`} value={link} />
      ))}
    </section>
  );
}
