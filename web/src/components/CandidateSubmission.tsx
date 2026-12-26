import { useCallback, useState } from 'react';

import type { AssessmentQuestion, AuthoredQuestion, Report, ScoredSubmission, SubmittedCode } from '../api/types';
import { formatMoment, formatPoints } from '../domain/format';
import { VERDICTS, outcomeOf } from '../domain/verdicts';
import { useLoad } from '../hooks/useLoad';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { CodeEditor } from './CodeEditor';
import { Disclosure } from './Disclosure';
import { JudgedTests } from './JudgedTests';
import { LoadedContent } from './LoadedContent';
import { Problem } from './Notice';
import { SubmissionSteps } from './SubmissionSteps';
import { VerdictMark } from './VerdictMark';

interface Props {
  submission: ScoredSubmission;
  /** The question in the assessment, which names the version that was judged. */
  question: AssessmentQuestion;
  /** For people, for example "Python". */
  languageName: string;
  /** True for the one whose points the candidate got. */
  isCounting: boolean;
  /** Loads the results again, after this one was sent to the judge once more. */
  onRejudged: () => void;
}

/** One submission of a candidate. It opens to show the code and every test, also the hidden ones. */
export function CandidateSubmission({ submission, question, languageName, isCounting, onRejudged }: Props) {
  const [isOpen, setOpen] = useState(false);
  const { id, submittedAt, score } = submission;
  const outcome = outcomeOf(submission);
  return (
    <Disclosure
      id={`submission-${id}`}
      isOpen={isOpen}
      onToggle={() => setOpen(!isOpen)}
      summary={
        <>
          <span className="text-sm">{formatMoment(submittedAt)}</span>
          <span className="min-w-24 text-muted">{languageName}</span>
          {outcome ? <VerdictMark verdict={outcome} withName /> : <span>Waiting for the verdict.</span>}
          {score !== null && (
            <span className="font-mono text-sm">
              {formatPoints(score)} / {question.points}
            </span>
          )}
          {isCounting && <span className="text-sm text-muted">This one counts.</span>}
        </>
      }
    >
      {outcome === 'systemError' && <Rejudge id={id} onRejudged={onRejudged} />}
      <Details id={id} question={question} languageName={languageName} />
    </Disclosure>
  );
}

function Rejudge({ id, onRejudged }: { id: string; onRejudged: () => void }) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  return (
    <div className="mb-6 max-w-[70ch]">
      <p>{VERDICTS.systemError.meaning}</p>
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      <div className="mt-4">
        <Button
          disabled={submission.isPending}
          onClick={() =>
            void run(async () => {
              await api.send('POST', `submissions/${id}/rejudge`);
              onRejudged();
            })
          }
        >
          Judge it again
        </Button>
      </div>
    </div>
  );
}

function Details({ id, question, languageName }: { id: string; question: AssessmentQuestion; languageName: string }) {
  const { api } = useSession();
  const { problemId, version } = question;
  const load = useCallback(
    () =>
      Promise.all([
        api.send<SubmittedCode>('GET', `results/submissions/${id}`),
        api.send<Report>('GET', `results/submissions/${id}/report`),
        // The version that was judged, not the newest one: its limits and tests belong to this verdict.
        api.send<AuthoredQuestion>('GET', `problems/${problemId}/versions/${version}`),
      ]),
    [api, id, problemId, version],
  );
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {([code, report, authored]) => (
        <>
          <CodeEditor label={`${authored.kind === 'Sql' ? 'Query' : 'Program'} in ${languageName}`} languageKey={code.languageKey} value={code.source} />
          <JudgedTests
            question={authored}
            tests={code.tests}
            report={report}
            timeFactor={code.timeMultiplier}
            whose="The candidate's"
          />
          <SubmissionSteps code={code} />
        </>
      )}
    </LoadedContent>
  );
}
