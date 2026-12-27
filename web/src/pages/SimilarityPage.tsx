import { useCallback } from 'react';
import { useParams } from 'react-router';

import type { Similarity } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { SimilarPairRow } from '../components/SimilarPairRow';
import { notesOf } from '../domain/similarity';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/** Solutions of an assessment that share more than chance explains, pair by pair. */
export function SimilarityPage() {
  const { id = '' } = useParams();
  const { api } = useSession();
  const load = useCallback(() => api.send<Similarity>('GET', `assessments/${id}/similarity`), [api, id]);
  const [similarity, reload] = useLoad(load);
  return (
    <LoadedContent content={similarity} reload={reload}>
      {(data) => (
        <>
          <PageHeading title={`Similar solutions of "${data.assessmentTitle}"`}>
            A hint to read both, and no proof. A small question has few good answers, so honest people can write much the same.
          </PageHeading>
          <div className="mt-6 flex flex-wrap gap-3">
            <ButtonLink look="quiet" to={`/assessments/${id}`}>
              Back to the assessment
            </ButtonLink>
            {data.notJudged > 0 && (
              <ButtonLink look="quiet" to={`/assessments/${id}/results`}>
                Candidates to judge
              </ButtonLink>
            )}
            <Button look="quiet" onClick={reload}>
              Compare again
            </Button>
          </div>
          <ul className="mt-8 grid max-w-[70ch] gap-1 text-sm text-muted">
            {notesOf(data).map((note) => (
              <li key={note}>{note}</li>
            ))}
          </ul>
          {data.pairs.length === 0 ? (
            <p className="mt-8">
              No two {data.notJudged > 0 && 'of the compared '}solutions share {data.from}% or more.
            </p>
          ) : (
            <>
              <ul className="mt-8 border-t border-muted">
                {data.pairs.map((pair) => (
                  <SimilarPairRow
                    key={`${pair.first.submissionId} ${pair.second.submissionId}`}
                    assessmentId={id}
                    pair={pair}
                  />
                ))}
              </ul>
              <p className="mt-4 max-w-[70ch] text-sm text-muted">
                The first percentage says how much of the shorter solution is also in the other one, whatever its names and
                comments are. With the same names it is lower when somebody renamed things, and also when two people had the
                same idea.
              </p>
            </>
          )}
        </>
      )}
    </LoadedContent>
  );
}
