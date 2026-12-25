import { useCallback, useState } from 'react';
import { Link, useParams } from 'react-router';

import type { Company } from '../api/types';
import { Button } from '../components/Button';
import { ColleagueInvitations } from '../components/ColleagueInvitations';
import { ConfirmAction } from '../components/ConfirmAction';
import { Field } from '../components/Field';
import { LoadedContent } from '../components/LoadedContent';
import { Problem } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { StatusLabel } from '../components/StatusLabel';
import { useLoad } from '../hooks/useLoad';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';

/** One company, as an Admin manages it. */
export function CompanyPage() {
  const { id = '' } = useParams();
  const { api } = useSession();
  const load = useCallback(() => api.send<Company>('GET', `organizations/${id}`), [api, id]);
  const [company, reload] = useLoad(load);
  return (
    <>
      <Link to="/companies" className="text-sm text-muted underline underline-offset-4 hover:text-ink">
        All companies
      </Link>
      <LoadedContent content={company} reload={reload}>
        {(first) => <Opened first={first} reload={reload} />}
      </LoadedContent>
    </>
  );
}

function Opened({ first, reload }: { first: Company; reload: () => void }) {
  const { api } = useSession();
  /** Every change answers with the company, so nothing has to be loaded again. */
  const [company, setCompany] = useState(first);
  const { id, name, isActive } = company;
  const [activation, runActivation] = useSubmit();
  const path = `organizations/${id}`;

  const suspend = async () => setCompany(await api.send<Company>('POST', `${path}/suspend`));
  const activate = () => runActivation(async () => setCompany(await api.send<Company>('POST', `${path}/activate`)));

  return (
    <div className="mt-4">
      <PageHeading title={name} />
      <div className="mt-4">
        <StatusLabel label={isActive ? 'Active' : 'Suspended'} isActive={isActive} />
      </div>
      <ColleagueInvitations companyId={id} canInvite={isActive} />
      <Rename company={company} onChange={setCompany} />

      <section aria-label="Access" className="mt-12">
        <h2 className="text-lg font-semibold">Access</h2>
        <div className="mt-4">
          {isActive ? (
            <ConfirmAction look="quiet" action="Suspend company" confirm="Suspend now" onConfirm={suspend} onReload={reload}>
              Its recruiters cannot sign in any more, and whoever is signed in is out within ten minutes. Candidates cannot
              start, but those who have started can finish. Nothing is deleted, and you can lift this at any time.
            </ConfirmAction>
          ) : (
            <div className="grid max-w-[70ch] justify-items-start gap-4">
              <p>Its recruiters cannot sign in, and its candidates cannot start. All data is still there.</p>
              {activation.problem && <Problem>{activation.problem}</Problem>}
              <Button disabled={activation.isPending} onClick={() => void activate()}>
                Lift the suspension
              </Button>
            </div>
          )}
        </div>
      </section>
    </div>
  );
}

function Rename({ company, onChange }: { company: Company; onChange: (company: Company) => void }) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const [name, setName] = useState(company.name);
  const save = () =>
    run(async () => {
      const changed = await api.send<Company>('PUT', `organizations/${company.id}`, { name });
      // The api removes spaces at both ends.
      setName(changed.name);
      onChange(changed);
    });
  return (
    <section aria-label="Name" className="mt-12">
      <h2 className="text-lg font-semibold">Name</h2>
      <form
        className="mt-4 grid max-w-xl gap-4"
        onSubmit={(event) => {
          event.preventDefault();
          void save();
        }}
      >
        <Field
          name="name"
          label="Name of the company"
          required
          maxLength={200}
          autoComplete="off"
          hint="Candidates see it above their assessments."
          value={name}
          problem={submission.fields['name']}
          onChange={(event) => setName(event.target.value)}
        />
        {submission.problem && <Problem>{submission.problem}</Problem>}
        {name !== company.name && (
          <div>
            <Button type="submit" look="quiet" disabled={submission.isPending}>
              Save this name
            </Button>
          </div>
        )}
      </form>
    </section>
  );
}
