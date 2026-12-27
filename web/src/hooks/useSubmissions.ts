import { useEffect, useState } from 'react';

import type { SubmissionDetails, SubmissionSummary } from '../api/types';
import { useSession } from '../session/session';

/** Where programs go: answers that count, or tries before the clock starts. Both addresses work the same way. */
export type Place = 'submissions' | 'practice';

/** How often the page asks whether a submission is judged. */
const ASK_EVERY_MS = 1000;

const isWaiting = ({ status }: SubmissionSummary) => status === 'Queued' || status === 'Running';

/** The entry of the list that belongs to a complete submission. */
const summaryOf = ({ tests, ...rest }: SubmissionDetails): SubmissionSummary => {
  const hidden = rest.hiddenTests;
  return {
    ...rest,
    passedTests: tests.filter(({ verdict }) => verdict === 'Accepted').length + (hidden?.passed ?? 0),
    // Hidden tests that nobody talks about yet are not counted either.
    judgedTests: tests.length + (hidden && hidden.passed !== null ? hidden.total : 0),
  };
};

/**
 * All submissions of an attempt to one place, newest first. While one of them waits for its verdict, the page
 * asks for it every second.
 */
export function useSubmissions(
  attemptId: string,
  earlier: SubmissionSummary[],
  place: Place = 'submissions',
): [SubmissionSummary[], submit: (questionId: string, languageId: string, source: string) => Promise<void>] {
  const { api } = useSession();
  const [submissions, setSubmissions] = useState(earlier);

  const submit = async (questionId: string, languageId: string, source: string) => {
    const created = await api.send<SubmissionDetails>('POST', `attempts/${attemptId}/${place}`, {
      questionId,
      languageId,
      source,
    });
    setSubmissions((all) => [summaryOf(created), ...all]);
  };

  // As one text, so the effect starts again only when a submission joins or leaves the queue.
  const waiting = submissions
    .filter(isWaiting)
    .map(({ id }) => id)
    .join(' ');
  useEffect(() => {
    if (!waiting) {
      return;
    }
    let timer = 0;
    let isCurrent = true;
    const ask = async () => {
      const answers = await Promise.allSettled(
        waiting.split(' ').map((id) => api.send<SubmissionDetails>('GET', `${place}/${id}`)),
      );
      if (!isCurrent) {
        return;
      }
      // Without an answer, the submission simply keeps waiting. The next round asks again.
      const known = new Map(
        answers
          .filter((answer) => answer.status === 'fulfilled')
          .map(({ value }) => [value.id, summaryOf(value)] as const),
      );
      setSubmissions((all) => all.map((submission) => known.get(submission.id) ?? submission));
      timer = window.setTimeout(() => void ask(), ASK_EVERY_MS);
    };
    timer = window.setTimeout(() => void ask(), ASK_EVERY_MS);
    return () => {
      isCurrent = false;
      window.clearTimeout(timer);
    };
  }, [api, place, waiting]);

  return [submissions, submit];
}
