import type { Question } from '../api/types';
import type { Choice } from '../hooks/useChoices';
import { Button } from './Button';
import { Problem } from './Notice';

interface Props {
  question: Question;
  choice: Choice | undefined;
  onChoose: (optionId: string) => void;
}

/** The options of a multiple choice question. A click saves, and the last one counts. */
export function ChoiceQuestion({ question, choice, onChoose }: Props) {
  return (
    <>
      <fieldset className="mt-8 grid max-w-[70ch] gap-2">
        <legend className="mb-3 font-semibold">Choose one answer</legend>
        {question.options.map(({ id, text }) => {
          const isChosen = choice?.optionId === id;
          return (
            <label
              key={id}
              className={`flex cursor-pointer items-baseline gap-3 rounded-panel border px-4 py-3 hover:bg-raised ${
                isChosen ? 'border-action bg-surface' : 'border-line'
              }`}
            >
              <input
                type="radio"
                name={question.id}
                checked={isChosen}
                onChange={() => onChoose(id)}
                className="translate-y-0.5 accent-action"
              />
              <span>{text}</span>
            </label>
          );
        })}
      </fieldset>
      {choice?.status === 'failed' ? (
        <div className="mt-4 grid max-w-[70ch] justify-items-start gap-4">
          <Problem>Your answer is not saved. {choice.problem}</Problem>
          <Button look="quiet" onClick={() => onChoose(choice.optionId)}>
            Save again
          </Button>
        </div>
      ) : (
        <p role="status" className="mt-4 text-sm text-muted">
          {choice?.status === 'saving' && 'Saving.'}
          {choice?.status === 'saved' && 'Saved. You can change it until the time is over.'}
          {!choice && 'A wrong answer costs nothing.'}
        </p>
      )}
    </>
  );
}
