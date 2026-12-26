import { useCallback } from 'react';
import { useLocation, useParams } from 'react-router';

import type { AuthoredQuestion, CatalogueLanguage } from '../api/types';
import { ButtonLink } from '../components/Button';
import { ExpectedAnswer } from '../components/ExpectedAnswer';
import { LoadedContent } from '../components/LoadedContent';
import { Success } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { Prose } from '../components/Prose';
import { Sample } from '../components/Sample';
import { count } from '../domain/format';
import { KINDS, pathOf } from '../domain/questions';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/** One question with everything, as its author sees it. */
export function QuestionPage() {
  const { id = '' } = useParams();
  const { api } = useSession();
  const load = useCallback(
    () =>
      Promise.all([
        api.send<AuthoredQuestion>('GET', `problems/${id}`),
        api.send<CatalogueLanguage[]>('GET', 'languages'),
      ]),
    [api, id],
  );
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {([question, languages]) => <Authored question={question} languages={languages} />}
    </LoadedContent>
  );
}

function Authored({ question, languages }: { question: AuthoredQuestion; languages: CatalogueLanguage[] }) {
  const { state } = useSession();
  const { state: arrival } = useLocation();
  const { id, title, kind, difficulty, isPublic, version, isFrozen } = question;
  const isAdmin = state.status === 'signedIn' && state.account.role === 'Admin';
  // A recruiter reads the library and writes own questions. For an Admin, the library is the own work.
  const isOwn = isPublic === isAdmin;
  const isSaved = (arrival as { isSaved?: boolean } | null)?.isSaved === true;

  return (
    <>
      <PageHeading title={title}>
        {KINDS[kind]}, {difficulty.toLowerCase()}, version {version}. {isPublic ? 'From the public library.' : 'From your company.'}
      </PageHeading>
      {isSaved && (
        <div className="mt-6 max-w-[70ch]">
          <Success>Saved.</Success>
        </div>
      )}
      <div className="mt-6 flex flex-wrap items-center gap-3">
        {isOwn && <ButtonLink to={`/questions/${id}/edit`}>Change</ButtonLink>}
        <ButtonLink look={isOwn ? 'quiet' : 'main'} to={`/questions/new/${pathOf(kind)}?from=${id}`}>
          Make a copy
        </ButtonLink>
        <p className="text-sm text-muted">
          {isOwn
            ? isFrozen && `A published assessment uses version ${version}. A change becomes version ${version + 1}.`
            : 'The copy belongs to your company, and you can change it.'}
        </p>
      </div>
      <div className="mt-10">
        <Prose text={question.statement} />
      </div>
      {kind === 'MultipleChoice' ? (
        <Options question={question} />
      ) : (
        <Judging question={question} languages={languages} />
      )}
    </>
  );
}

function Options({ question: { options, explanation } }: { question: AuthoredQuestion }) {
  return (
    <>
      <h2 className="mt-10 text-lg font-semibold">Options</h2>
      <ol className="mt-4 grid max-w-[70ch] gap-2">
        {options.map(({ text, isCorrect }) => (
          // The api refuses two options with the same text.
          <li
            key={text}
            className={`flex flex-wrap justify-between gap-x-6 rounded-panel border px-4 py-3 ${
              isCorrect ? 'border-accepted' : 'border-line'
            }`}
          >
            {text} {isCorrect && <span className="text-accepted">Right answer</span>}
          </li>
        ))}
      </ol>
      {explanation && (
        <>
          <h2 className="mt-10 text-lg font-semibold">Why it is right</h2>
          <p className="mt-4 max-w-[70ch] whitespace-pre-line">{explanation}</p>
        </>
      )}
    </>
  );
}

function Judging({ question, languages }: { question: AuthoredQuestion; languages: CatalogueLanguage[] }) {
  const { kind, limits, languageIds, orderMatters, tests } = question;
  const isSql = kind === 'Sql';
  const names = languages
    .filter(({ id }) => languageIds.includes(id))
    // For a query, the version says which database it is.
    .map(({ displayName, version, isEnabled }) => `${isSql ? version : displayName}${isEnabled ? '' : ' (disabled)'}`);
  return (
    <>
      <dl className="mt-10 grid max-w-[70ch] gap-x-8 gap-y-3 sm:grid-cols-[auto_1fr]">
        <dt className="text-muted">{isSql ? 'Database' : 'Languages'}</dt>
        <dd>{names.join(', ') || 'None yet'}</dd>
        {isSql && (
          <>
            <dt className="text-muted">Order of the rows</dt>
            <dd>{orderMatters ? 'Counts' : 'Does not count'}</dd>
          </>
        )}
        {limits && (
          <>
            <dt className="text-muted">Limits per test</dt>
            <dd>
              {limits.wallTimeMs / 1000} s, {limits.memoryMb} MB
            </dd>
          </>
        )}
      </dl>
      <h2 className="mt-10 text-lg font-semibold">{count(tests.length, 'test')}</h2>
      <ol>
        {tests.map(({ input, expected, isHidden, weight }, index) => (
          // The tests have no name of their own, and this page never changes their order.
          <li key={index} className="border-b border-line py-6">
            <p className="mb-3">
              Test {index + 1}{' '}
              <span className="text-muted">
                {isHidden ? 'hidden' : 'visible as an example'}, weight {weight}
              </span>
            </p>
            <div className="grid gap-4 md:grid-cols-2">
              <Sample label={isSql ? 'Script for the tables' : 'Input'} text={input} />
              <ExpectedAnswer kind={kind} prefix="Expected" text={expected} />
            </div>
          </li>
        ))}
      </ol>
    </>
  );
}
