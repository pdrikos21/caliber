import { useCallback, useState } from 'react';

import type { CatalogueLanguage } from '../api/types';
import { LoadedContent } from '../components/LoadedContent';
import { Problem } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { StatusLabel } from '../components/StatusLabel';
import { KINDS } from '../domain/questions';
import { useLoad } from '../hooks/useLoad';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';

/** The language catalogue. An Admin decides what authors may choose. */
export function LanguagesPage() {
  const { api } = useSession();
  const load = useCallback(() => api.send<CatalogueLanguage[]>('GET', 'languages'), [api]);
  const [languages, reload] = useLoad(load);
  return (
    <>
      <PageHeading title="Languages">
        What authors can choose for new questions. Published assessments and their results stay as they are. A new
        language needs a sandbox of its own, so it arrives with a new version of Caliber.
      </PageHeading>
      <LoadedContent content={languages} reload={reload}>
        {(first) => <Catalogue first={first} />}
      </LoadedContent>
    </>
  );
}

function Catalogue({ first }: { first: CatalogueLanguage[] }) {
  const { api } = useSession();
  const [languages, setLanguages] = useState(first);
  const [submission, run] = useSubmit();
  const toggle = ({ id, isEnabled }: CatalogueLanguage) =>
    run(async () => {
      const changed = await api.send<CatalogueLanguage>('POST', `languages/${id}/${isEnabled ? 'disable' : 'enable'}`);
      setLanguages((all) => all.map((language) => (language.id === id ? changed : language)));
    });
  return (
    <>
      {submission.problem && (
        <div className="mt-8 max-w-[70ch]">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      {/* A narrow screen scrolls the table and not the whole page. */}
      <div className="mt-8 overflow-x-auto">
        <table className="w-full text-left">
          <thead className="text-sm text-muted">
            <tr className="border-b border-muted">
              <th className="px-3 py-2 font-normal">Language</th>
              <th className="px-3 py-2 font-normal">Version</th>
              <th className="px-3 py-2 font-normal">Answers</th>
              <th className="px-3 py-2 font-normal">State</th>
              <th className="px-3 py-2 font-normal">Change</th>
            </tr>
          </thead>
          <tbody>
            {languages.map((language) => {
              const { id, displayName, version, kind, isEnabled } = language;
              return (
                <tr key={id} className="border-b border-line">
                  <th scope="row" className="px-3 py-3 font-semibold">
                    {displayName}
                  </th>
                  <td className="px-3 py-3 whitespace-nowrap">{version}</td>
                  <td className="px-3 py-3 whitespace-nowrap">{KINDS[kind]}</td>
                  <td className="px-3 py-3">
                    <StatusLabel label={isEnabled ? 'Offered' : 'Not offered'} isActive={isEnabled} />
                  </td>
                  <td className="px-3 py-3 whitespace-nowrap">
                    <button
                      type="button"
                      aria-label={`${isEnabled ? 'Stop offering' : 'Offer again'}: ${displayName} ${version}`}
                      disabled={submission.isPending}
                      onClick={() => void toggle(language)}
                      className="text-action underline underline-offset-4"
                    >
                      {isEnabled ? 'Stop offering' : 'Offer again'}
                    </button>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </>
  );
}
