import { useCallback, useState } from 'react';

import type { Attempt, PracticeRoom } from '../api/types';
import { ButtonLink } from '../components/Button';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { ProgramAnswer } from '../components/ProgramAnswer';
import { ProgramTask } from '../components/ProgramTask';
import { Prose } from '../components/Prose';
import { useDrafts } from '../hooks/useDrafts';
import { useLoad } from '../hooks/useLoad';
import { useSubmissions } from '../hooks/useSubmissions';
import { useSession } from '../session/session';

/** The editor and the judge before the clock starts, with a small task of Caliber. */
export function Practice({ attempt: { id, organizationName } }: { attempt: Attempt }) {
  const { api } = useSession();
  const load = useCallback(() => api.send<PracticeRoom>('GET', `attempts/${id}/practice`), [api, id]);
  const [content, reload] = useLoad(load);
  return (
    <>
      <PageHeading title="Practice">
        The clock does not run here. Nothing on this page counts, and {organizationName} sees nothing of it.
      </PageHeading>
      <LoadedContent content={content} reload={reload}>
        {(room) => <Room attemptId={id} room={room} />}
      </LoadedContent>
      <div className="mt-12 border-t border-line pt-6">
        {/* The button that starts the clock stands only next to what a candidate has to know. */}
        <ButtonLink look="quiet" to={`/attempts/${id}`}>
          Back to the start page
        </ButtonLink>
      </div>
    </>
  );
}

function Room({ attemptId, room: { questions, submissions: earlier } }: { attemptId: string; room: PracticeRoom }) {
  const [openId, setOpenId] = useState(questions[0]?.id);
  const [drafts, changeDraft] = useDrafts(attemptId, questions);
  const [submissions, submit] = useSubmissions(attemptId, earlier, 'practice');
  const task = questions.find(({ id }) => id === openId);
  if (!task) {
    return <p className="mt-8">There is nothing to practise for this assessment.</p>;
  }
  return (
    <>
      {questions.length > 1 && (
        <div role="group" aria-label="Task" className="mt-8 flex flex-wrap gap-6 border-b border-line">
          {questions.map(({ id, kind }) => (
            <button
              key={id}
              type="button"
              aria-pressed={id === openId}
              onClick={() => setOpenId(id)}
              className={`-mb-px border-b-2 py-2 hover:text-action ${id === openId ? 'border-action' : 'border-transparent text-muted'}`}
            >
              {kind === 'Sql' ? 'A query' : 'A program'}
            </button>
          ))}
        </div>
      )}
      {/* With a key of its own, nothing of the other task is left in the editor. */}
      <article key={task.id} className="mt-8 min-w-0">
        <h2 className="text-xl font-semibold">{task.title}</h2>
        <div className="mt-4">
          <Prose text={task.statement} />
        </div>
        <ProgramTask question={task} />
        <ProgramAnswer
          question={task}
          draft={drafts[task.id]!}
          recorder={null}
          onDraft={(changes) => changeDraft(task.id, changes)}
          submissions={submissions.filter(({ questionId }) => questionId === task.id)}
          onSubmit={async (languageId, source) => {
            await submit(task.id, languageId, source);
            changeDraft(task.id, { submitted: source });
          }}
          place="practice"
        />
      </article>
    </>
  );
}
