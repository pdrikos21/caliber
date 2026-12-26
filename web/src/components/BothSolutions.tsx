import { useCallback } from 'react';

import type { QuestionResult, SubmittedCode } from '../api/types';
import { formatPoints } from '../domain/format';
import { countingOf } from '../domain/results';
import { outcomeOf } from '../domain/verdicts';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';
import { CodeEditor } from './CodeEditor';
import { LoadedContent } from './LoadedContent';
import { VerdictMark } from './VerdictMark';

/** One candidate and the answer to the question. */
interface Answer {
  name: string;
  result: QuestionResult;
}

/** The answers of two candidates to the same question, next to each other. */
export function BothSolutions({ answers }: { answers: [Answer, Answer] }) {
  return (
    <div className="mt-3 grid gap-x-6 gap-y-8 lg:grid-cols-2">
      {answers.map(({ name, result }, index) => (
        // Two people can have the same name, and they never change their places here.
        <section key={index} aria-label={`Answer of ${name}`} className="min-w-0">
          <h3 className="font-semibold">{name}</h3>
          {result.kind === 'MultipleChoice' ? <Choice result={result} /> : <Program name={name} result={result} />}
        </section>
      ))}
    </div>
  );
}

function Choice({ result: { chosenOption, isChoiceRight } }: { result: QuestionResult }) {
  return (
    <p className={`mt-2 ${chosenOption === null ? 'text-muted' : ''}`}>
      {chosenOption ?? 'No answer.'}{' '}
      {chosenOption !== null && (
        <span className={`text-sm ${isChoiceRight ? 'text-accepted' : 'text-wrong'}`}>{isChoiceRight ? 'Right' : 'Wrong'}</span>
      )}
    </p>
  );
}

function Program({ name, result }: Answer) {
  // Without points, the newest one shows best how far somebody came.
  const submission = countingOf(result) ?? result.submissions[0];
  return submission ? (
    <Code name={name} result={result} submission={submission} />
  ) : (
    <p className="mt-2 text-muted">Nothing submitted.</p>
  );
}

function Code({ name, result, submission }: Answer & { submission: QuestionResult['submissions'][number] }) {
  const { api } = useSession();
  const { id } = submission;
  const load = useCallback(() => api.send<SubmittedCode>('GET', `results/submissions/${id}`), [api, id]);
  const [code, reload] = useLoad(load);
  const outcome = outcomeOf(submission);
  return (
    <LoadedContent content={code} reload={reload}>
      {({ source, languageKey, language }) => (
        <>
          <p className="mt-1 mb-3 flex flex-wrap items-baseline gap-x-6 gap-y-1 text-sm">
            <span className="text-muted">{language}</span>
            {outcome ? <VerdictMark verdict={outcome} withName /> : <span>Waiting for the verdict.</span>}
            {submission.score !== null && (
              <span className="font-mono">
                {formatPoints(submission.score)} / {result.points}
              </span>
            )}
          </p>
          <CodeEditor label={`Solution of ${name}`} languageKey={languageKey} value={source} />
        </>
      )}
    </LoadedContent>
  );
}
