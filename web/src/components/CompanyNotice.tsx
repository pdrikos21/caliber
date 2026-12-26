import type { Attempt } from '../api/types';

/**
 * What the company looks at besides the answers. Candidates read it before the clock starts, and
 * the api accepts nothing that is not in here. So a new switch needs a new sentence.
 */
export function CompanyNotice({ attempt }: { attempt: Attempt }) {
  const { organizationName, comparesSolutions, recordsEvents, recordsWriting } = attempt;
  if (!comparesSolutions && !recordsEvents && !recordsWriting) {
    return null;
  }
  return (
    <section aria-label="What the company looks at" className="mt-10 max-w-[65ch]">
      <h2 className="text-lg font-semibold">What the company looks at</h2>
      <ul className="mt-4 grid list-disc gap-2 pl-6">
        {recordsEvents && (
          <li>
            The page notes when another tab, window or program is in front of it and for how long, but not what it is. It also
            notes when you paste something into the editor and how long it is{recordsWriting ? '.' : ', but not the text.'}
          </li>
        )}
        {recordsWriting && (
          <li>
            Every change in the editor is recorded, so {organizationName} can play back how you wrote your answer. Everything
            that you paste there is part of it, so paste nothing private.
          </li>
        )}
        {comparesSolutions && (
          <li>
            After you finish, your programs and queries are compared with those of the other candidates. When two are very
            similar, a person at {organizationName} reads both.
          </li>
        )}
      </ul>
      <p className="mt-4">
        None of this changes your points by itself.
        {(recordsEvents || recordsWriting) && ' Nothing outside this page is recorded: not your screen, your camera or your files.'}
      </p>
    </section>
  );
}
