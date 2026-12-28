import { useState } from 'react';
import { Link } from 'react-router';

import type { Assessment, AssessmentQuestion, CatalogueLanguage } from '../api/types';
import { allowedOf } from '../domain/assessments';
import { count } from '../domain/format';
import { KINDS } from '../domain/questions';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Problem } from './Notice';
import { QuestionPlace, type QuestionChange } from './QuestionPlace';
import { QuestionSkills } from './QuestionSkills';
import { SkillTags } from './SkillTags';

interface Props {
  assessment: Assessment;
  languages: CatalogueLanguage[];
  /** Gets the assessment as the server has it after a change. */
  onChange: (assessment: Assessment) => void;
}

const linkButton = 'text-action underline underline-offset-4 disabled:text-muted disabled:no-underline';

/** The questions in their order. In a draft, each of them can be changed, moved and removed. Skills can always change. */
export function AssessmentQuestions({ assessment, languages, onChange }: Props) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  /** The question that somebody clicked last. A message belongs to it. */
  const [activeId, setActiveId] = useState<string | null>(null);
  /** The form that is open: "place" or "skills", and the id of its question. */
  const [open, setOpen] = useState<string | null>(null);
  const toggle = (form: string) => setOpen(open === form ? null : form);
  const { questions, status } = assessment;

  const namesOf = (ids: string[]) => languages.filter(({ id }) => ids.includes(id)).map(({ displayName }) => displayName);

  /** One change at a time, because each answer holds the whole assessment. */
  const send = (method: 'PUT' | 'DELETE', { id }: AssessmentQuestion, part = '', body?: object) => {
    if (submission.isPending) {
      return;
    }
    setActiveId(id);
    void run(async () => {
      onChange(await api.send<Assessment>(method, `assessments/${assessment.id}/questions/${id}${part}`, body));
      setOpen((last) => (last === `${part === '/skills' ? 'skills' : 'place'} ${id}` && part !== '/position' ? null : last));
    });
  };

  return (
    <ol className="mt-4 border-t border-line">
      {questions.map((question) => {
        const { id, problemId, position, title, points, version, newestVersion } = question;
        return (
          <li key={id} className="border-b border-line py-4">
            <div className="flex flex-wrap items-baseline gap-x-8 gap-y-2">
              <div className="min-w-0 grow">
                <h3 className="font-semibold">
                  {position}.{' '}
                  <Link to={`/questions/${problemId}`} className="underline underline-offset-4 hover:text-action">
                    {title}
                  </Link>
                </h3>
                <p className="mb-2 text-sm text-muted">{describe(question, namesOf(allowedOf(assessment, question)))}</p>
                <SkillTags skills={question.skills} />
              </div>
              <p className="font-mono text-sm">
                {count(points, 'point')}
                {assessment.isTimedPerQuestion && <Minutes minutes={question.minutes} />}
              </p>
            </div>
            {status === 'Draft' && newestVersion > version && (
              <p className="mt-2 text-sm text-limit">
                This is version {version}, and there is a version {newestVersion}. To use it, remove the question and add it
                again.
              </p>
            )}
            <div className="mt-2 flex flex-wrap gap-x-6 gap-y-2 text-sm">
              {status === 'Draft' && (
                <>
                  <button
                    type="button"
                    className={linkButton}
                    aria-label={`Change question ${position}`}
                    aria-expanded={open === `place ${id}`}
                    onClick={() => toggle(`place ${id}`)}
                  >
                    Change
                  </button>
                  <button
                    type="button"
                    className={linkButton}
                    aria-label={`Move question ${position} up`}
                    disabled={position === 1}
                    onClick={() => send('PUT', question, '/position', { position: position - 1 })}
                  >
                    Move up
                  </button>
                  <button
                    type="button"
                    className={linkButton}
                    aria-label={`Move question ${position} down`}
                    disabled={position === questions.length}
                    onClick={() => send('PUT', question, '/position', { position: position + 1 })}
                  >
                    Move down
                  </button>
                  <button
                    type="button"
                    className={linkButton}
                    aria-label={`Remove question ${position}`}
                    onClick={() => send('DELETE', question)}
                  >
                    Remove
                  </button>
                </>
              )}
              {status !== 'Draft' && question.kind !== 'MultipleChoice' && (
                <Link
                  to={`/assessments/${assessment.id}/questions/${id}/tests`}
                  className={linkButton}
                  aria-label={`Tests of question ${position}`}
                >
                  Tests{question.leftOutTests > 0 && `, ${question.leftOutTests} left out`}
                </Link>
              )}
              <button
                type="button"
                className={linkButton}
                aria-label={`Skills of question ${position}`}
                aria-expanded={open === `skills ${id}`}
                onClick={() => toggle(`skills ${id}`)}
              >
                {question.skills.length > 0 ? 'Change skills' : 'Name skills'}
              </button>
            </div>
            {submission.problem && activeId === id && (
              <div className="mt-4 max-w-[70ch]">
                <Problem>{submission.problem}</Problem>
              </div>
            )}
            {open === `place ${id}` && (
              <QuestionPlace
                assessment={assessment}
                question={question}
                languages={languages}
                isPending={submission.isPending}
                onSave={(change: QuestionChange) => send('PUT', question, '', change)}
                onCancel={() => setOpen(null)}
              />
            )}
            {open === `skills ${id}` && (
              <QuestionSkills
                question={question}
                isPending={submission.isPending}
                onSave={(skills) => send('PUT', question, '/skills', { skills })}
                onCancel={() => setOpen(null)}
              />
            )}
          </li>
        );
      })}
    </ol>
  );
}

function Minutes({ minutes }: { minutes: number | null }) {
  return minutes === null ? <span className="text-limit">, no time yet</span> : <>, {count(minutes, 'minute')}</>;
}

/** Kind, difficulty, and the languages if this question is limited to some. */
const describe = ({ kind, difficulty }: AssessmentQuestion, names: string[]): string =>
  `${KINDS[kind]}, ${difficulty.toLowerCase()}${names.length > 0 ? `, only in ${names.join(', ')}` : ''}`;
