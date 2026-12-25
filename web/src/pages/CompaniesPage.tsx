import { useCallback, useState } from 'react';
import { Link, useNavigate } from 'react-router';

import type { Company, Page } from '../api/types';
import { Button } from '../components/Button';
import { Field } from '../components/Field';
import { LoadedContent } from '../components/LoadedContent';
import { Problem } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { PAGE_SIZE, Pager } from '../components/Pager';
import { StatusLabel } from '../components/StatusLabel';
import { useLoad } from '../hooks/useLoad';
import { useSearch } from '../hooks/useSearch';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';

/** The first page of an Admin: every company, and the way to a new one. */
export function CompaniesPage() {
  const { api } = useSession();
  const { page, change } = useSearch();
  const load = useCallback(
    () => api.send<Page<Company>>('GET', `organizations?size=${PAGE_SIZE}&page=${page}`),
    [api, page],
  );
  const [companies, reload] = useLoad(load);

  return (
    <>
      <PageHeading title="Companies">Each company sees only its own questions, assessments and results.</PageHeading>
      <NewCompany />
      <LoadedContent content={companies} reload={reload}>
        {({ items, total }) =>
          total === 0 ? (
            <p className="mt-10">There is no company yet.</p>
          ) : (
            <>
              <ul className="mt-10 max-w-3xl border-t border-line">
                {items.map(({ id, name, isActive }) => (
                  <li key={id} className="flex flex-wrap items-baseline justify-between gap-x-6 gap-y-1 border-b border-line py-3">
                    <Link
                      to={`/companies/${id}`}
                      className="min-w-0 font-semibold wrap-anywhere underline underline-offset-4 hover:text-action"
                    >
                      {name}
                    </Link>
                    <StatusLabel label={isActive ? 'Active' : 'Suspended'} isActive={isActive} />
                  </li>
                ))}
              </ul>
              <Pager
                page={page}
                total={total}
                noun="company"
                plural="companies"
                onPage={(next) => change('page', String(next))}
              />
            </>
          )
        }
      </LoadedContent>
    </>
  );
}

/** A company starts with a name. Its page then offers to invite the first recruiter. */
function NewCompany() {
  const { api } = useSession();
  const navigate = useNavigate();
  const [submission, run] = useSubmit();
  const [name, setName] = useState('');
  const create = () =>
    run(async () => {
      const { id } = await api.send<Company>('POST', 'organizations', { name });
      await navigate(`/companies/${id}`);
    });
  return (
    <form
      className="mt-8 grid max-w-xl gap-4"
      onSubmit={(event) => {
        event.preventDefault();
        void create();
      }}
    >
      <Field
        name="name"
        label="New company"
        required
        maxLength={200}
        autoComplete="off"
        hint="Its first recruiter gets a link on the next page."
        value={name}
        problem={submission.fields['name']}
        onChange={(event) => setName(event.target.value)}
      />
      {submission.problem && <Problem>{submission.problem}</Problem>}
      <div>
        <Button type="submit" disabled={submission.isPending}>
          Create company
        </Button>
      </div>
    </form>
  );
}
