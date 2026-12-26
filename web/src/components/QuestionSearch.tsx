import { useCallback, type ReactNode } from 'react';
import { Link } from 'react-router';

import type { Page, QuestionSummary } from '../api/types';
import { DIFFICULTIES, KINDS } from '../domain/questions';
import { useKnownSkills } from '../hooks/useKnownSkills';
import { useLoad } from '../hooks/useLoad';
import { useSearch } from '../hooks/useSearch';
import { useSession } from '../session/session';
import { Button } from './Button';
import { SelectField } from './FormFields';
import { LoadedContent } from './LoadedContent';
import { PAGE_SIZE, Pager } from './Pager';

interface Props {
  /** Shows whether a question is from the library or from the own company. */
  withOwner: boolean;
  /** What can be done with a question right here, in a column of its own. */
  action?: (question: QuestionSummary) => ReactNode;
}

/** All questions that the person can use, with a search. */
export function QuestionSearch({ withOwner, action }: Props) {
  const { api } = useSession();
  const { params, page, change } = useSearch();
  const query = new URLSearchParams({ size: String(PAGE_SIZE), page: String(page) });
  for (const name of ['search', 'kind', 'difficulty', 'skill']) {
    const value = params.get(name);
    if (value) {
      query.set(name, value);
    }
  }
  const address = `problems?${query}`;
  const load = useCallback(() => api.send<Page<QuestionSummary>>('GET', address), [api, address]);
  const [questions, reload] = useLoad(load);
  const known = useKnownSkills();
  const skill = params.get('skill') ?? '';

  return (
    <>
      <form
        // With another address, such as after the back button, the field shows the search of that address.
        key={params.get('search')}
        role="search"
        className="mt-10 grid items-end gap-4 sm:grid-cols-2 lg:grid-cols-[1fr_11rem_9rem_13rem]"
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
        {(known.length > 0 || skill) && (
          <SelectField label="Skill" value={skill} onChange={(event) => change('skill', event.target.value)}>
            <option value="">All</option>
            {/* A bookmark can name a skill that nobody uses any more. */}
            {(known.includes(skill) || !skill ? known : [skill, ...known]).map((name) => (
              <option key={name}>{name}</option>
            ))}
          </SelectField>
        )}
      </form>

      <LoadedContent content={questions} reload={reload}>
        {({ items, total }) =>
          items.length === 0 ? (
            <p className="mt-8">No question matches. Try another search, or write a new one.</p>
          ) : (
            <>
              <QuestionTable questions={items} withOwner={withOwner} action={action} />
              <Pager page={page} total={total} noun="question" onPage={(next) => change('page', String(next))} />
            </>
          )
        }
      </LoadedContent>
    </>
  );
}

function QuestionTable({
  questions,
  withOwner,
  action,
}: {
  questions: QuestionSummary[];
  withOwner: boolean;
  action: Props['action'];
}) {
  return (
    // A narrow screen scrolls the table and not the whole page.
    <div className="mt-8 overflow-x-auto">
      <table className="w-full text-left">
        <thead className="text-sm text-muted">
          <tr className="border-b border-muted">
            <th className="px-3 py-2 font-normal">Title</th>
            <th className="px-3 py-2 font-normal">Kind</th>
            <th className="px-3 py-2 font-normal">Difficulty</th>
            <th className="px-3 py-2 font-normal">Skills</th>
            {withOwner && <th className="px-3 py-2 font-normal">From</th>}
            {action && <th className="px-3 py-2 font-normal">In this assessment</th>}
          </tr>
        </thead>
        <tbody>
          {questions.map((question) => {
            const { id, title, kind, difficulty, isPublic, skills } = question;
            return (
              <tr key={id} className="border-b border-line">
                <th scope="row" className="px-3 py-3 font-semibold">
                  <Link to={`/questions/${id}`} className="underline underline-offset-4 hover:text-action">
                    {title}
                  </Link>
                </th>
                <td className="px-3 py-3 whitespace-nowrap">{KINDS[kind]}</td>
                <td className="px-3 py-3">{difficulty}</td>
                <td className="px-3 py-3 text-sm text-muted">{skills.join(', ')}</td>
                {withOwner && (
                  <td className="px-3 py-3 whitespace-nowrap">{isPublic ? 'Public library' : 'Your company'}</td>
                )}
                {action && <td className="px-3 py-3 whitespace-nowrap">{action(question)}</td>}
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
