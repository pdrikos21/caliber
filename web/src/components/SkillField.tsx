import { useId, useState } from 'react';

import { MAX_SKILLS, MAX_SKILL_LENGTH, proposalsFor, withSkills } from '../domain/skills';
import { useKnownSkills } from '../hooks/useKnownSkills';

interface Props {
  label: string;
  hint: string;
  skills: readonly string[];
  onChange: (skills: string[]) => void;
}

/** A field for some skills. Enter, a comma, or leaving the field adds what was typed. */
export function SkillField({ label, hint, skills, onChange }: Props) {
  const id = useId();
  const known = useKnownSkills();
  const [typed, setTyped] = useState('');
  const isFull = skills.length >= MAX_SKILLS;

  const add = (text: string) => {
    if (text.trim()) {
      onChange(withSkills(skills, text));
    }
    setTyped('');
  };
  return (
    <div>
      <label htmlFor={id} className="font-semibold">
        {label}
      </label>
      {skills.length > 0 && (
        <ul className="mt-1 mb-2 flex flex-wrap gap-2">
          {skills.map((skill) => (
            <li key={skill} className="flex items-center rounded-panel border border-muted bg-surface text-sm">
              <span className="py-1 pl-3">{skill}</span>
              <button
                type="button"
                aria-label={`Remove ${skill}`}
                onClick={() => onChange(skills.filter((other) => other !== skill))}
                className="px-3 py-1 text-muted hover:text-ink"
              >
                &times;
              </button>
            </li>
          ))}
        </ul>
      )}
      <input
        id={id}
        list={`${id}-known`}
        aria-describedby={`${id}-hint`}
        autoComplete="off"
        maxLength={MAX_SKILL_LENGTH}
        disabled={isFull}
        value={typed}
        onChange={({ target: { value } }) => (value.includes(',') ? add(value) : setTyped(value))}
        onKeyDown={(event) => {
          // Without a text, Enter sends the form as in every other field.
          if (event.key === 'Enter' && typed.trim()) {
            event.preventDefault();
            add(typed);
          }
        }}
        // Somebody who types a name and then clicks on "Save" means that name as well.
        onBlur={() => add(typed)}
        className="mt-1 w-full rounded-panel border border-muted bg-surface px-3 py-2 disabled:opacity-60"
      />
      <datalist id={`${id}-known`}>
        {proposalsFor(known, skills).map((name) => (
          <option key={name}>{name}</option>
        ))}
      </datalist>
      <p id={`${id}-hint`} className="mt-1 text-sm text-muted">
        {isFull ? `These are ${MAX_SKILLS}, and a question cannot have more. Remove one to add another.` : hint}
      </p>
    </div>
  );
}
