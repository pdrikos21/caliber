import { useState } from 'react';

import type { Assessment } from '../api/types';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { CheckField } from './FormFields';
import { Problem } from './Notice';

interface Props {
  assessment: Assessment;
  onChange: (assessment: Assessment) => void;
}

/** Decides what is recorded while candidates work. Possible at any time, because it changes no points. */
export function RecordingSetting({ assessment: { id, recordsEvents, recordsWriting }, onChange }: Props) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const [events, setEvents] = useState(recordsEvents);
  const [writing, setWriting] = useState(recordsWriting);

  const save = () =>
    run(async () => onChange(await api.send<Assessment>('PUT', `assessments/${id}/recording`, { events, writing })));

  return (
    <section aria-label="What is recorded" className="mt-12">
      <h2 className="text-lg font-semibold">What is recorded</h2>
      <form
        className="mt-3 grid max-w-[70ch] justify-items-start gap-4"
        onSubmit={(event) => {
          event.preventDefault();
          void save();
        }}
      >
        <div>
          <CheckField
            label="Leaving the page and pasting"
            checked={events}
            onChange={(event) => setEvents(event.target.checked)}
          />
          <p className="mt-1 text-sm text-muted">
            When and for how long another tab, window or program was in front, and when something was pasted and how long it
            was. Neither what was open nor the pasted text.
          </p>
        </div>
        <div>
          <CheckField
            label="How programs and queries are written"
            checked={writing}
            onChange={(event) => setWriting(event.target.checked)}
          />
          <p className="mt-1 text-sm text-muted">
            Every change in the editor, so you can play it back. That includes the text of everything that was pasted.
          </p>
        </div>
        {(events || writing) && (
          <p className="text-sm text-muted">
            Candidates read about it before they start, so it only concerns those who start after you saved this. It is a
            hint for you and never changes points. Many people write in their own editor first and then paste.
          </p>
        )}
        {submission.problem && <Problem>{submission.problem}</Problem>}
        {/* Without a change there is nothing to save. */}
        {(events !== recordsEvents || writing !== recordsWriting) && (
          <Button type="submit" look="quiet" disabled={submission.isPending}>
            Save this setting
          </Button>
        )}
      </form>
    </section>
  );
}
