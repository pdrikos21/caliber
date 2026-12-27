import { useState } from 'react';

import type { Decision, DecisionOutcome, Review } from '../api/types';
import { formatMoment } from '../domain/format';
import { MAX_COMMENT_LENGTH, OUTCOMES } from '../domain/reviews';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { TextAreaField } from './FormFields';
import { Problem } from './Notice';

interface Props {
  attemptId: string;
  review: Review;
  onChange: (review: Review) => void;
  onReload: () => void;
}

/** What the company decided, with its reason. Another decision is added and never replaces the last one. */
export function DecisionPart({ attemptId, review, onChange, onReload }: Props) {
  const [isOpen, setOpen] = useState(false);
  const [newest, ...earlier] = review.decisions;
  return (
    <section aria-label="Decision" className="mt-10 max-w-[70ch]">
      <h3 className="font-semibold">Decision</h3>
      {newest ? <Taken decision={newest} isNewest /> : <p className="mt-1">Nobody has decided yet.</p>}
      {isOpen ? (
        <DecisionForm
          attemptId={attemptId}
          seen={review.decisions.length}
          onDecided={(changed) => {
            setOpen(false);
            onChange(changed);
          }}
          onReload={onReload}
          onCancel={() => setOpen(false)}
        />
      ) : (
        <div className="mt-4">
          <Button look="quiet" onClick={() => setOpen(true)}>
            {newest ? 'Decide again' : 'Decide'}
          </Button>
        </div>
      )}
      {earlier.length > 0 && (
        <>
          <h4 className="mt-6 text-sm text-muted">Earlier decisions</h4>
          <ol className="mt-2 grid gap-4 border-l border-line pl-4">
            {earlier.map((decision, index) => (
              // They are only added at the front, so counting from the end never changes.
              <li key={earlier.length - index}>
                <Taken decision={decision} />
              </li>
            ))}
          </ol>
        </>
      )}
    </section>
  );
}

/** One decision with its reason. */
export function Taken({ decision: { outcome, reason, decidedBy, decidedAt }, isNewest = false }: { decision: Decision; isNewest?: boolean }) {
  return (
    <>
      <p className="mt-1">
        <span className={isNewest ? 'text-xl font-semibold' : ''}>{OUTCOMES[outcome]}</span>{' '}
        <span className="text-sm text-muted">
          {decidedBy}, {formatMoment(decidedAt)}
        </span>
      </p>
      <p className="mt-1 whitespace-pre-wrap [overflow-wrap:anywhere]">{reason}</p>
    </>
  );
}

interface FormProps {
  attemptId: string;
  /** How many decisions stand on the page. When a colleague was faster, the api refuses. */
  seen: number;
  onDecided: (review: Review) => void;
  onReload: () => void;
  onCancel: () => void;
}

function DecisionForm({ attemptId, seen, onDecided, onReload, onCancel }: FormProps) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  // Nothing is chosen at the start. A decision about a person should not be a default.
  const [outcome, setOutcome] = useState<DecisionOutcome | null>(null);
  const [reason, setReason] = useState('');
  return (
    <form
      aria-label="Your decision"
      className="mt-4"
      onSubmit={(event) => {
        event.preventDefault();
        void run(async () =>
          onDecided(await api.send<Review>('POST', `results/${attemptId}/review/decisions`, { seen, outcome, reason: reason.trim() })),
        );
      }}
    >
      <fieldset className="flex flex-wrap gap-x-8 gap-y-2">
        <legend className="sr-only">What you decide</legend>
        {(Object.keys(OUTCOMES) as DecisionOutcome[]).map((choice) => (
          <label key={choice} className="inline-flex cursor-pointer items-baseline gap-2">
            <input
              type="radio"
              name="outcome"
              required
              checked={outcome === choice}
              onChange={() => setOutcome(choice)}
              className="translate-y-0.5 accent-action"
            />
            {OUTCOMES[choice]}
          </label>
        ))}
      </fieldset>
      <div className="mt-4">
        <TextAreaField
          label="Reason"
          hint="It stays in the list, also when somebody decides again. Caliber tells the candidate nothing."
          required
          rows={3}
          maxLength={MAX_COMMENT_LENGTH}
          value={reason}
          onChange={(event) => setReason(event.target.value)}
        />
      </div>
      <p className="mt-2 text-sm text-muted">
        &ldquo;Accepted&rdquo; and &ldquo;Rejected&rdquo; close the scorecards. &ldquo;On hold&rdquo; opens them again.
      </p>
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      <div className="mt-4 flex flex-wrap gap-3">
        {submission.code === 'conflict' ? (
          <Button onClick={onReload}>Show the latest state</Button>
        ) : (
          <Button type="submit" disabled={submission.isPending || !outcome || !reason.trim()}>
            Save the decision
          </Button>
        )}
        <Button look="quiet" onClick={onCancel}>
          Cancel
        </Button>
      </div>
    </form>
  );
}
