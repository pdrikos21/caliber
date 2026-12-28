import { useCallback, useState } from 'react';

import type { QuestionTest, QuestionTests, TestEffect } from '../api/types';
import { useLoad } from '../hooks/useLoad';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { TextAreaField } from './FormFields';
import { LoadedContent } from './LoadedContent';
import { Problem } from './Notice';
import { PointChanges } from './PointChanges';

/** Matches the limit of the api. */
const MAX_REASON = 500;

interface Props {
  /** Address of the tests of the question. */
  path: string;
  test: QuestionTest;
  onChange: (tests: QuestionTests) => void;
  onCancel: () => void;
  /** Shows the latest state, after a colleague was faster. */
  onReload: () => void;
}

/** Shows whose points change before anything happens, asks why, and only then does it. */
export function TestChangeForm({ path, test, onChange, onCancel, onReload }: Props) {
  const { api } = useSession();
  const { id, position, isLeftOut } = test;
  const load = useCallback(
    () => api.send<TestEffect>('GET', `${path}/${id}/effect?isLeftOut=${!isLeftOut}`),
    [api, path, id, isLeftOut],
  );
  const [effect, reload] = useLoad(load);
  const [submission, run] = useSubmit();
  const [reason, setReason] = useState('');
  const save = (stamp: string) =>
    run(async () => onChange(await api.send<QuestionTests>('PUT', `${path}/${id}`, { stamp, isLeftOut: !isLeftOut, reason })));

  return (
    <div role="group" aria-label={`Change test ${position}`} className="mt-6 border-l-4 border-limit bg-surface px-4 py-4">
      <LoadedContent content={effect} reload={reload}>
        {(data) => (
          <form
            onSubmit={(event) => {
              event.preventDefault();
              void save(data.stamp);
            }}
          >
            <h3 className="font-semibold">
              {isLeftOut ? `When test ${position} counts again` : `When test ${position} counts for nobody`}
            </h3>
            <PointChanges effect={data} before="Now" after="Then" />
            <p className="mt-4 max-w-[70ch] text-sm text-muted">
              No program runs again, and you can take it back.
              {!isLeftOut &&
                ' The other tests share the points of the question. Candidates read that a test was taken out, and never why.'}
            </p>
            <div className="mt-6 max-w-[70ch]">
              <TextAreaField
                label="Why"
                hint="Your colleagues read it here, for as long as the assessment exists."
                rows={2}
                maxLength={MAX_REASON}
                required
                value={reason}
                onChange={(event) => setReason(event.target.value)}
              />
            </div>
            {submission.problem && (
              <div className="mt-4 max-w-[70ch]">
                <Problem>{submission.problem}</Problem>
              </div>
            )}
            <div className="mt-4 flex flex-wrap gap-3">
              {submission.code === 'conflict' ? (
                <Button onClick={onReload}>Show the latest state</Button>
              ) : (
                <Button type="submit" disabled={submission.isPending || reason.trim() === ''}>
                  {isLeftOut ? 'Count it again' : 'Leave it out for everybody'}
                </Button>
              )}
              <Button look="quiet" onClick={onCancel}>
                Not now
              </Button>
            </div>
          </form>
        )}
      </LoadedContent>
    </div>
  );
}
