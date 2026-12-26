import { useCallback, useState } from 'react';
import { Link } from 'react-router';

import type { SimilarPair, SimilarSolution, SubmittedCode } from '../api/types';
import { count, formatMoment } from '../domain/format';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';
import { CodeEditor } from './CodeEditor';
import { Disclosure } from './Disclosure';
import { LoadedContent } from './LoadedContent';

interface Props {
  assessmentId: string;
  pair: SimilarPair;
}

/** Two similar solutions as one line. It opens to show both next to each other. */
export function SimilarPairRow({ assessmentId, pair }: Props) {
  const [isOpen, setOpen] = useState(false);
  const { first, second, percent, percentWithNames, questionPosition, questionTitle, language } = pair;
  return (
    <Disclosure
      id={`pair-${first.submissionId}-${second.submissionId}`}
      isOpen={isOpen}
      onToggle={() => setOpen(!isOpen)}
      summary={
        <>
          <span className="min-w-14 font-mono text-lg font-semibold">{percent}%</span>
          <span className="min-w-56 font-semibold">
            {first.candidateName} and {second.candidateName}
          </span>
          <span>
            {questionPosition}. {questionTitle}
          </span>
          <span className="text-muted">{language}</span>
          <span className="text-sm text-muted">{percentWithNames}% with the same names</span>
        </>
      }
    >
      <SideBySide assessmentId={assessmentId} pair={pair} />
    </Disclosure>
  );
}

function SideBySide({ assessmentId, pair: { first, second } }: Props) {
  const { api } = useSession();
  const load = useCallback(
    () =>
      Promise.all(
        [first.submissionId, second.submissionId].map((id) => api.send<SubmittedCode>('GET', `results/submissions/${id}`)),
      ),
    [api, first.submissionId, second.submissionId],
  );
  const [codes, reload] = useLoad(load);
  return (
    <LoadedContent content={codes} reload={reload}>
      {([firstCode, secondCode]) => (
        <div className="mt-3 grid gap-x-6 gap-y-8 lg:grid-cols-2">
          <Side assessmentId={assessmentId} solution={first} code={firstCode!} />
          <Side assessmentId={assessmentId} solution={second} code={secondCode!} />
        </div>
      )}
    </LoadedContent>
  );
}

interface SideProps {
  assessmentId: string;
  solution: SimilarSolution;
  code: SubmittedCode;
}

function Side({ assessmentId, solution: { attemptId, candidateName, candidateEmail, lines }, code }: SideProps) {
  const ranges = lines.map(({ from, to }) => (from === to ? String(from) : `${from} to ${to}`)).join(', ');
  const amount = lines.reduce((sum, { from, to }) => sum + to - from + 1, 0);
  return (
    // Long lines of code scroll in their own box and do not make the page wider.
    <section aria-label={candidateName} className="min-w-0">
      <h3>
        <Link
          to={`/assessments/${assessmentId}/results/${attemptId}`}
          className="font-semibold underline underline-offset-4 hover:text-action"
        >
          {candidateName}
        </Link>{' '}
        <span className="text-sm text-muted">{candidateEmail}</span>
      </h3>
      <p className="mt-1 mb-3 text-sm text-muted">
        Handed in {formatMoment(code.submittedAt)}. {count(amount, 'shared line')}: {ranges}.
      </p>
      <CodeEditor
        label={`Solution of ${candidateName}`}
        languageKey={code.languageKey}
        value={code.source}
        marked={lines}
      />
    </section>
  );
}
