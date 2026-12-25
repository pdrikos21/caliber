import { NavLink } from 'react-router';

import type { Question } from '../api/types';
import { count } from '../domain/format';
import { ButtonLink } from './Button';

interface Props {
  attemptId: string;
  questions: Question[];
  /** Questions that have an answer on the server. */
  answered: ReadonlySet<string>;
}

/** All questions with their points and whether they are answered. Any order is allowed. */
export function QuestionNav({ attemptId, questions, answered }: Props) {
  return (
    // On a narrow screen the question itself comes first.
    <nav aria-label="Questions" className="max-lg:order-last">
      <ol className="border-t border-line">
        {questions.map(({ id, position, title, points }) => (
          <li key={id} className="border-b border-line">
            <NavLink
              to={`/attempts/${attemptId}/questions/${position}`}
              className={({ isActive }) =>
                `flex gap-3 border-l-2 px-3 py-2 hover:bg-raised ${
                  isActive ? 'border-action bg-surface' : 'border-transparent'
                }`
              }
            >
              <span className="font-mono text-muted">{position}</span>
              <span className="min-w-0">
                <span className="block break-words">{title}</span>
                <span className="block text-sm text-muted">
                  {count(points, 'point')}, {answered.has(id) ? 'answered' : 'not answered'}
                </span>
              </span>
            </NavLink>
          </li>
        ))}
      </ol>
      <div className="mt-6">
        <ButtonLink look="quiet" to={`/attempts/${attemptId}/hand-in`}>
          Finish and hand in
        </ButtonLink>
      </div>
    </nav>
  );
}
