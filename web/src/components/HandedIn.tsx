import { useCallback } from 'react';

import type { Answers, SubmissionSummary } from '../api/types';
import { count } from '../domain/format';
import { useLoad } from '../hooks/useLoad';
import { useSubmissions } from '../hooks/useSubmissions';
import { useSession } from '../session/session';
import { LoadedContent } from './LoadedContent';

/** After the end: what became of the programs and queries. Some companies tell about hidden tests only here. */
export function HandedIn({ attemptId }: { attemptId: string }) {
  const { api } = useSession();
  const load = useCallback(() => api.send<Answers>('GET', `attempts/${attemptId}/answers`), [api, attemptId]);
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {(answers) => <Tests attemptId={attemptId} answers={answers} />}
    </LoadedContent>
  );
}

function Tests({ attemptId, answers: { submissions: earlier, questionIds } }: { attemptId: string; answers: Answers }) {
  // The last submissions may still wait for their verdict.
  const [submissions] = useSubmissions(attemptId, earlier);
  if (submissions.length === 0) {
    return null;
  }
  return (
    <section aria-label="Your programs and queries" className="mt-8">
      <h2 className="text-lg font-semibold">Your programs and queries</h2>
      <dl className="mt-3 grid max-w-[60ch] grid-cols-[auto_1fr] gap-x-8 gap-y-2">
        {questionIds.map((id, index) => {
          const own = submissions.filter(({ questionId }) => questionId === id);
          return (
            own.length > 0 && (
              <div key={id} className="contents">
                <dt className="text-muted">Question {index + 1}</dt>
                {/* A screen reader hears the last verdicts when they arrive. */}
                <dd role="status">{describe(own)}</dd>
              </div>
            )
          );
        })}
      </dl>
    </section>
  );
}

/** The submission with the most passed tests, in words. */
function describe(own: SubmissionSummary[]): string {
  if (own.some(({ status }) => status === 'Queued' || status === 'Running')) {
    return 'Waiting for the verdict.';
  }
  const passed = Math.max(...own.map(({ passedTests }) => passedTests));
  const all = Math.max(...own.map(({ judgedTests }) => judgedTests));
  if (passed === 0) {
    return 'No test passed.';
  }
  if (passed === all) {
    return all === 1 ? 'The test passed.' : `All ${all} tests passed.`;
  }
  return `At best, ${passed} of ${count(all, 'test')} passed.`;
}
