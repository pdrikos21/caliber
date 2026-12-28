import { useCallback, useState } from 'react';
import { useParams } from 'react-router';

import type { Assessment, AuthoredQuestion, AuthoredTest, QuestionTest, QuestionTests } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { ExpectedAnswer } from '../components/ExpectedAnswer';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { PointChanges } from '../components/PointChanges';
import { Sample } from '../components/Sample';
import { TestChangeForm } from '../components/TestChangeForm';
import { count, formatMoment } from '../domain/format';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/** The tests of a question in a published assessment. A wrong one can be left out here, for everybody at once. */
export function QuestionTestsPage() {
  const { id = '', questionId = '' } = useParams();
  const { api } = useSession();
  const path = `assessments/${id}/questions/${questionId}/tests`;
  const load = useCallback(async () => {
    const [found, assessment] = await Promise.all([
      api.send<QuestionTests>('GET', path),
      api.send<Assessment>('GET', `assessments/${id}`),
    ]);
    // The version that candidates got, and not the newest one.
    const version = assessment.questions.find((question) => question.id === questionId)?.version;
    return { found, authored: await api.send<AuthoredQuestion>('GET', `problems/${found.problemId}/versions/${version}`) };
  }, [api, path, id, questionId]);
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {({ found, authored }) => <Tests assessmentId={id} path={path} first={found} authored={authored} onReload={reload} />}
    </LoadedContent>
  );
}

interface Props {
  assessmentId: string;
  path: string;
  /** The state when the page was loaded. A change brings the next one. */
  first: QuestionTests;
  authored: AuthoredQuestion;
  onReload: () => void;
}

function Tests({ assessmentId, path, first, authored, onReload }: Props) {
  const [found, setFound] = useState(first);
  /** The test whose form is open. */
  const [openId, setOpenId] = useState<string | null>(null);
  const { tests, history, effect } = found;
  const counting = tests.filter(({ isLeftOut }) => !isLeftOut);
  return (
    <>
      <PageHeading title={`Tests of "${found.title}"`}>
        Question {found.position} of &ldquo;{found.assessmentTitle}&rdquo;, {count(found.points, 'point')}. When a test turns out
        to be wrong, leave it out here. It then counts for nobody, whatever they answered.
      </PageHeading>
      <div className="mt-6 flex flex-wrap gap-3">
        <ButtonLink look="quiet" to={`/assessments/${assessmentId}`}>
          Back to the assessment
        </ButtonLink>
        <ButtonLink look="quiet" to={`/assessments/${assessmentId}/results`}>
          Results
        </ButtonLink>
      </div>
      <ol className="mt-8 border-t border-line">
        {tests.map((test) => {
          // The positions start at 1 and follow the order of the tests.
          const written = authored.tests[test.position - 1];
          return (
            <li key={test.id} className="border-b border-line py-6">
              <Heading test={test} />
              {written && <Content kind={authored.kind} test={written} />}
              {openId === test.id ? (
                <TestChangeForm
                  path={path}
                  test={test}
                  onChange={(next) => {
                    setFound(next);
                    setOpenId(null);
                  }}
                  onCancel={() => setOpenId(null)}
                  onReload={onReload}
                />
              ) : (
                <div className="mt-4">
                  {!test.isLeftOut && counting.length === 1 ? (
                    <p className="text-sm text-muted">
                      {tests.length === 1 ? 'It is the only test' : 'It is the only test that still counts'}, so it has to stay.
                    </p>
                  ) : (
                    <Button look="quiet" onClick={() => setOpenId(test.id)}>
                      {test.isLeftOut ? `Count test ${test.position} again` : `Leave test ${test.position} out`}
                    </Button>
                  )}
                </div>
              )}
            </li>
          );
        })}
      </ol>
      {counting.length < tests.length && (
        <section aria-labelledby="effect">
          <h2 id="effect" className="mt-10 text-lg font-semibold">
            What the left out {tests.length - counting.length === 1 ? 'test' : 'tests'} changed
          </h2>
          <PointChanges effect={effect} before="With every test" after="Now" />
        </section>
      )}
      {history.length > 0 && (
        <section aria-labelledby="history">
          <h2 id="history" className="mt-10 text-lg font-semibold">
            Who changed it
          </h2>
          <ol className="mt-3 grid max-w-[75ch] gap-3">
            {history.map(({ position, isLeftOut, reason, changedBy, changedAt }) => (
              <li key={`${changedAt} ${position}`}>
                Test {position} {isLeftOut ? 'was left out' : 'counted again'}: {reason}
                <span className="block text-sm text-muted">
                  {changedBy}, {formatMoment(changedAt)}
                </span>
              </li>
            ))}
          </ol>
        </section>
      )}
    </>
  );
}

/** Number, kind and success of a test. One that nobody passed is worth reading again. */
function Heading({ test: { position, isHidden, weight, isLeftOut, passed, judged } }: { test: QuestionTest }) {
  return (
    <>
      <h2>
        <span className="font-semibold">Test {position}</span>{' '}
        <span className="text-muted">
          {isHidden ? 'hidden' : 'visible as an example'}, weight {weight}
        </span>
        {isLeftOut && <span className="text-limit">, left out</span>}
      </h2>
      <p className="mt-1 text-sm">
        {judged === 0 ? 'No submission has reached it yet.' : `${passed} of ${count(judged, 'submission')} passed it.`}
        {judged > 0 && passed === 0 && !isLeftOut && (
          <span className="text-limit"> Nobody did, so read once more whether it is right.</span>
        )}
      </p>
    </>
  );
}

function Content({ kind, test }: { kind: AuthoredQuestion['kind']; test: AuthoredTest }) {
  return (
    <div className="mt-3 grid gap-4 md:grid-cols-2">
      <Sample label={kind === 'Sql' ? 'Script for the tables' : 'Input'} text={test.input} />
      <ExpectedAnswer kind={kind} prefix="Expected" text={test.expected} />
    </div>
  );
}
