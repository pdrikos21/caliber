import { useNavigate } from 'react-router';

import type { AttemptResult } from '../api/types';
import { formatDay } from '../domain/format';
import { useSession } from '../session/session';
import { ConfirmAction } from './ConfirmAction';

interface Props {
  assessmentId: string;
  attemptId: string;
  result: AttemptResult;
  onReload: () => void;
}

/** The end of the page about a candidate: when everything is deleted, and a button to do it now. */
export function DeleteCandidate({ assessmentId, attemptId, result: { status, deletesAt }, onReload }: Props) {
  const { api } = useSession();
  const navigate = useNavigate();
  const remove = async () => {
    await api.send('DELETE', `results/${attemptId}`);
    // This page has nothing to show any more, so the way back must not lead here.
    await navigate(`/assessments/${assessmentId}/results`, { replace: true });
  };
  return (
    <section aria-label="Deleting" className="mt-14 border-t border-line pt-6 print:hidden">
      <h2 className="text-lg font-semibold">Deleting</h2>
      <p className="mt-2 mb-4 max-w-[70ch] text-muted">
        {deletesAt === null
          ? 'Everything about this candidate stays until you delete it.'
          : `Everything about this candidate is deleted on ${formatDay(deletesAt)}. Save a report before that if you still need it.`}{' '}
        {status === 'Running' && 'While the time runs, nobody can delete the candidate.'}
      </p>
      {status !== 'Running' && (
        <ConfirmAction
          action="Delete this candidate"
          confirm="Delete everything now"
          look="quiet"
          onConfirm={remove}
          onReload={onReload}
        >
          Answers, recordings, opinions, decisions, notes and the invitation go away for good. Nobody can bring them back, and the
          candidate does not find this assessment any more either.
        </ConfirmAction>
      )}
    </section>
  );
}
