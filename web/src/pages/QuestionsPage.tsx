import { useCallback } from 'react';
import { Link, useSearchParams } from 'react-router';

import type { Page, QuestionSummary } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { SelectField } from '../components/FormFields';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { count } from '../domain/format';
import { DIFFICULTIES, KINDS } from '../domain/questions';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

const PAGE_SIZE = 20;

/**
 * All questions that the person can use. What is searched stands in the address, so the back
 * button and a bookmark work.
 */
export function QuestionsPage() {
  const { api, state } = useSession();
  const [params, setParams] = useSearchParams();
  const isAdmin = state.status === 'signedIn' && state.account.role === 'Admin';
  const page = Math.max(1, Number(params.get('page')) || 1);
  const query = new URLSearchParams({ size: String(PAGE_SIZE), page: String(page) });
  for (const name of ['search', 'kind', 'difficulty']) {
    const value = params.get(name);
    if (value) {
      query.set(name, value);
    }
  }
  const address = `problems?${query}`;
  const load = useCallback(() => api.send<Page<QuestionSummary>>('GET', address), [api, address]);
  const [questions, reload] = useLoad(load);

  /** Changes one part of the search. Another search starts at its first page. */
  const change = (name: string, value: string) => {
    const next = new URLSearchParams(params);
    if (name !== 'page') {
      next.delete('page');
    }
    if (value) {
      next.set(name, value);
    } else {
      next.delete(name);
    }
    setParams(next);
  };

  return (
    <>
      <PageHeading title={isAdmin ? 'Public library' : 'Questions'}>
        {isAdmin
          ? 'Every company can use these questions. Only you can change them.'
          : 'Your own questions, and the public library that every company can use.'}
      </PageHeading>
      <div className="mt-6 flex flex-wrap gap-3">
        <ButtonLink to="/questions/new/code">New program question</ButtonLink>
        <ButtonLink to="/questions/new/choice" look="quiet">
          New multiple choice question
        </ButtonLink>
      </div>

      <form
        // With another address, such as after the back button, the field shows the search of that address.
        key={params.get('search')}
        role="search"
        className="mt-10 grid items-end gap-4 sm:grid-cols-2 lg:grid-cols-[1fr_12rem_12rem]"
        onSubmit={(event) => {
          event.preventDefault();
          change('search', String(new FormData(event.currentTarget).get('search')).trim());
        }}
      >
        <div>
          <label htmlFor="search" className="font-semibold">
            Title
          </label>
          <div className="mt-1 flex gap-2">
            <input
              id="search"
              name="search"
              type="search"
              defaultValue={params.get('search') ?? ''}
              className="w-full min-w-0 rounded-panel border border-muted bg-surface px-3 py-2"
            />
            <Button type="submit" look="quiet">
              Search
            </Button>
          </div>
        </div>
        <SelectField label="Kind" value={params.get('kind') ?? ''} onChange={(event) => change('kind', event.target.value)}>
          <option value="">All</option>
          {Object.entries(KINDS).map(([kind, name]) => (
            <option key={kind} value={kind}>
              {name}
            </option>
          ))}
        </SelectField>
        <SelectField
          label="Difficulty"
          value={params.get('difficulty') ?? ''}
          onChange={(event) => change('difficulty', event.target.value)}
        >
          <option value="">All</option>
          {DIFFICULTIES.map((difficulty) => (
            <option key={difficulty}>{difficulty}</option>
          ))}
        </SelectField>
      </form>

      <LoadedContent content={questions} reload={reload}>
        {({ items, total }) =>
          items.length === 0 ? (
            <p className="mt-8">No question matches. Try another search, or write a new one.</p>
          ) : (
            <>
              <QuestionTable questions={items} withOwner={!isAdmin} />
              <div className="mt-6 flex flex-wrap items-center gap-4">
                <p className="mr-auto text-muted">{count(total, 'question')}</p>
                {page > 1 && (
                  <Button look="quiet" onClick={() => change('page', String(page - 1))}>
                    Previous page
                  </Button>
                )}
                {page * PAGE_SIZE < total && (
                  <Button look="quiet" onClick={() => change('page', String(page + 1))}>
                    Next page
                  </Button>
                )}
              </div>
            </>
          )
        }
      </LoadedContent>
    </>
  );
}

function QuestionTable({ questions, withOwner }: { questions: QuestionSummary[]; withOwner: boolean }) {
  return (
    // A narrow screen scrolls the table and not the whole page.
    <div className="mt-8 overflow-x-auto">
      <table className="w-full text-left">
        <thead className="text-sm text-muted">
          <tr className="border-b border-muted">
            <th className="px-3 py-2 font-normal">Title</th>
            <th className="px-3 py-2 font-normal">Kind</th>
            <th className="px-3 py-2 font-normal">Difficulty</th>
            {withOwner && <th className="px-3 py-2 font-normal">From</th>}
          </tr>
        </thead>
        <tbody>
          {questions.map(({ id, title, kind, difficulty, isPublic }) => (
            <tr key={id} className="border-b border-line">
              <th scope="row" className="px-3 py-3 font-semibold">
                <Link to={`/questions/${id}`} className="underline underline-offset-4 hover:text-action">
                  {title}
                </Link>
              </th>
              <td className="px-3 py-3 whitespace-nowrap">{KINDS[kind]}</td>
              <td className="px-3 py-3">{difficulty}</td>
              {withOwner && <td className="px-3 py-3 whitespace-nowrap">{isPublic ? 'Public library' : 'Your company'}</td>}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
