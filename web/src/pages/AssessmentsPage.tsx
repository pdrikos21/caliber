import { useCallback } from 'react';
import { Link } from 'react-router';

import type { AssessmentSummary, Page } from '../api/types';
import { ButtonLink } from '../components/Button';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { PAGE_SIZE, Pager } from '../components/Pager';
import { StatusLabel } from '../components/StatusLabel';
import { STATUS } from '../domain/assessments';
import { useLoad } from '../hooks/useLoad';
import { useSearch } from '../hooks/useSearch';
import { useSession } from '../session/session';

/** The first page of a recruiter: the assessments of the own company. */
export function AssessmentsPage() {
  const { api } = useSession();
  const { page, change } = useSearch();
  const load = useCallback(
    () => api.send<Page<AssessmentSummary>>('GET', `assessments?size=${PAGE_SIZE}&page=${page}`),
    [api, page],
  );
  const [assessments, reload] = useLoad(load);

  return (
    <>
      <PageHeading title="Assessments" />
      <div className="mt-6">
        <ButtonLink to="/assessments/new">New assessment</ButtonLink>
      </div>
      <LoadedContent content={assessments} reload={reload}>
        {({ items, total }) =>
          total === 0 ? (
            <p className="mt-8">Your company has no assessments yet.</p>
          ) : (
            <>
              {/* A narrow screen scrolls the table and not the whole page. */}
              <div className="mt-8 overflow-x-auto">
                <table className="w-full text-left">
                  <thead className="text-sm text-muted">
                    <tr className="border-b border-muted">
                      <th className="px-3 py-2 font-normal">Title</th>
                      <th className="px-3 py-2 font-normal">Status</th>
                      <th className="px-3 py-2 font-normal">Time</th>
                      <th className="px-3 py-2 text-right font-normal">Minutes</th>
                      <th className="px-3 py-2 text-right font-normal">Questions</th>
                      <th className="px-3 py-2 text-right font-normal">Points</th>
                    </tr>
                  </thead>
                  <tbody>
                    {items.map((assessment) => (
                      <tr key={assessment.id} className="border-b border-line">
                        <th scope="row" className="px-3 py-3 font-semibold">
                          <Link
                            to={`/assessments/${assessment.id}`}
                            className="underline underline-offset-4 hover:text-action"
                          >
                            {assessment.title}
                          </Link>
                        </th>
                        <td className="px-3 py-3">
                          <StatusLabel label={STATUS[assessment.status]} isActive={assessment.status === 'Published'} />
                        </td>
                        <td className="px-3 py-3 whitespace-nowrap">
                          {assessment.isTimedPerQuestion ? 'Per question' : 'For all'}
                        </td>
                        <td className="px-3 py-3 text-right font-mono">{assessment.durationMinutes}</td>
                        <td className="px-3 py-3 text-right font-mono">{assessment.questionCount}</td>
                        <td className="px-3 py-3 text-right font-mono">{assessment.totalPoints}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pager page={page} total={total} noun="assessment" onPage={(next) => change('page', String(next))} />
            </>
          )
        }
      </LoadedContent>
    </>
  );
}
