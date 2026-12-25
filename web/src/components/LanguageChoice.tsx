import type { ReactNode } from 'react';

import type { CatalogueLanguage } from '../api/types';
import { CheckField } from './FormFields';

interface Props {
  legend: string;
  /** What the choice means here. */
  hint: ReactNode;
  /** Every language that can be chosen. */
  languages: CatalogueLanguage[];
  /** The ids of the chosen ones. */
  chosen: string[];
  onChange: (chosen: string[]) => void;
}

/** One box per language. */
export function LanguageChoice({ legend, hint, languages, chosen, onChange }: Props) {
  const toggle = (id: string, isChosen: boolean) =>
    // In the order of the catalogue, so ticking a box twice leaves everything as it was.
    onChange(
      languages.map((language) => language.id).filter((known) => (known === id ? isChosen : chosen.includes(known))),
    );
  return (
    <fieldset>
      <legend className="text-lg font-semibold">{legend}</legend>
      <p className="mt-1 text-sm text-muted">{hint}</p>
      <div className="mt-4 flex flex-wrap gap-x-8 gap-y-3">
        {languages.map(({ id, displayName, version }) => (
          <CheckField
            key={id}
            label={
              <>
                {displayName} <span className="text-sm text-muted">{version}</span>
              </>
            }
            checked={chosen.includes(id)}
            onChange={(event) => toggle(id, event.target.checked)}
          />
        ))}
      </div>
    </fieldset>
  );
}
