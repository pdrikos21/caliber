import { useCallback } from 'react';

import type { AssessmentStatus, AssessmentSummary, Page } from '../api/types';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { StatusLabel } from '../components/StatusLabel';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

const STATUS: Record<AssessmentStatus, string> = {
  Draft: 'Draft',
  Published: 'Open to candidates',
  Closed: 'Closed',
};

/** The first page of a recruiter: the assessments of the own company. */
export function AssessmentsPage() {
  const { api } = useSession();
  const load = useCallback(() => api.send<Page<AssessmentSummary>>('GET', 'assessments?size=100'), [api]);
  const [assessments, reload] = useLoad(load);

  return (
    <>
      <PageHeading title="Assessments" />
      <LoadedContent content={assessments} reload={reload}>
        {({ items }) =>
          items.length === 0 ? (
            <p className="mt-8">Your company has no assessments yet.</p>
          ) : (
            // A narrow screen scrolls the table and not the whole page.
            <div className="mt-8 overflow-x-auto">
              <table className="w-full text-left">
                <thead className="text-sm text-muted">
                  <tr className="border-b border-muted">
                    <th className="px-3 py-2 font-normal">Title</th>
                    <th className="px-3 py-2 font-normal">Status</th>
                    <th className="px-3 py-2 text-right font-normal">Minutes</th>
                    <th className="px-3 py-2 text-right font-normal">Questions</th>
                    <th className="px-3 py-2 text-right font-normal">Points</th>
                  </tr>
                </thead>
                <tbody>
                  {items.map((assessment) => (
                    <tr key={assessment.id} className="border-b border-line">
                      <th scope="row" className="px-3 py-3 font-semibold">
                        {assessment.title}
                      </th>
                      <td className="px-3 py-3">
                        <StatusLabel label={STATUS[assessment.status]} isActive={assessment.status === 'Published'} />
                      </td>
                      <td className="px-3 py-3 text-right font-mono">{assessment.durationMinutes}</td>
                      <td className="px-3 py-3 text-right font-mono">{assessment.questionCount}</td>
                      <td className="px-3 py-3 text-right font-mono">{assessment.totalPoints}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        }
      </LoadedContent>
    </>
  );
}
