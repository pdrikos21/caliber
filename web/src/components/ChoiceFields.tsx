import type { QuestionDraft } from '../domain/questions';
import { TextAreaField } from './FormFields';

interface Props {
  draft: QuestionDraft;
  onChange: (changes: Partial<QuestionDraft>) => void;
}

/** What only a multiple choice question has: four options, the right one, and why it is right. */
export function ChoiceFields({ draft, onChange }: Props) {
  const { options, correctOption, explanation } = draft;
  return (
    <>
      <fieldset className="mt-10 max-w-[70ch]">
        <legend className="text-lg font-semibold">Four options</legend>
        <p className="mt-1 text-sm text-muted">
          Mark the right one. Every candidate sees them in another order.
        </p>
        <ol className="mt-4 grid gap-3">
          {options.map((text, index) => (
            // There are always four, and they never change places.
            <li key={index} className="flex items-center gap-3">
              <input
                type="radio"
                name="correct"
                aria-label={`Option ${index + 1} is right`}
                checked={index === correctOption}
                onChange={() => onChange({ correctOption: index })}
                className="accent-action"
              />
              <input
                aria-label={`Option ${index + 1}`}
                required
                maxLength={1000}
                value={text}
                onChange={(event) =>
                  onChange({ options: options.map((old, place) => (place === index ? event.target.value : old)) })
                }
                className={`w-full rounded-panel border bg-surface px-3 py-2 ${
                  index === correctOption ? 'border-action' : 'border-muted'
                }`}
              />
            </li>
          ))}
        </ol>
      </fieldset>
      <div className="mt-8 max-w-[70ch]">
        <TextAreaField
          label="Why it is right"
          hint="For you and your colleagues. Candidates never see it."
          rows={3}
          maxLength={5000}
          value={explanation}
          onChange={(event) => onChange({ explanation: event.target.value })}
        />
      </div>
    </>
  );
}
