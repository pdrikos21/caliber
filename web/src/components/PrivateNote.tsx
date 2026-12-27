import { useState } from 'react';

import { MAX_NOTE_LENGTH } from '../domain/reviews';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { TextAreaField } from './FormFields';
import { Problem, Success } from './Notice';

/** A note that no colleague gets. An empty text deletes it. */
export function PrivateNote({ attemptId, first }: { attemptId: string; first: string }) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const [saved, setSaved] = useState(first);
  const [text, setText] = useState(first);
  const [isDone, setDone] = useState(false);

  const save = () =>
    run(async () => {
      await api.send('PUT', `results/${attemptId}/review/note`, { text });
      setSaved(text);
      setDone(true);
    });
  return (
    <form
      aria-label="Your own note"
      // Paper gets passed around, so the note never reaches it, whichever page somebody prints.
      className="mt-10 max-w-[70ch] print:hidden"
      onSubmit={(event) => {
        event.preventDefault();
        void save();
      }}
    >
      <TextAreaField
        label="Private note"
        hint="Nobody else reads it in Caliber. It is still information about a person, who may have a right to see it, so write nothing that you would not say to them."
        rows={4}
        maxLength={MAX_NOTE_LENGTH}
        value={text}
        onChange={(event) => {
          setText(event.target.value);
          setDone(false);
        }}
      />
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      {isDone && (
        <div className="mt-4">
          <Success>{saved.trim() ? 'The note is saved.' : 'The note is deleted.'}</Success>
        </div>
      )}
      {/* Without a change there is nothing to save. */}
      {text !== saved && (
        <div className="mt-4">
          <Button type="submit" look="quiet" disabled={submission.isPending}>
            Save the note
          </Button>
        </div>
      )}
    </form>
  );
}
