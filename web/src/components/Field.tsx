import { useId, useState, type ComponentProps } from 'react';

interface Props extends Omit<ComponentProps<'input'>, 'id' | 'className'> {
  /** Name of the value in the form and in the request. */
  name: string;
  label: string;
  /** A rule that is good to know before typing. */
  hint?: string;
  /** What the api said about this field. */
  problem?: string | undefined;
}

/** A labelled text field. The browser itself checks required, type and minLength before sending. */
export function Field({ label, hint, problem, type, ...rest }: Props) {
  const id = useId();
  const [isShown, setShown] = useState(false);
  const isPassword = type === 'password';
  return (
    <div>
      <div className="flex items-baseline justify-between">
        <label htmlFor={id} className="font-semibold">
          {label}
        </label>
        {isPassword && (
          <button
            type="button"
            aria-pressed={isShown}
            onClick={() => setShown(!isShown)}
            className="text-sm text-action underline underline-offset-4"
          >
            {isShown ? 'Hide password' : 'Show password'}
          </button>
        )}
      </div>
      <input
        id={id}
        type={isPassword && isShown ? 'text' : type}
        aria-describedby={`${id}-hint`}
        aria-invalid={problem !== undefined}
        className={`mt-1 w-full rounded-panel border bg-surface px-3 py-2 ${problem ? 'border-wrong' : 'border-muted'}`}
        {...rest}
      />
      <p id={`${id}-hint`} className={`mt-1 text-sm ${problem ? 'text-wrong' : 'text-muted'}`}>
        {problem ?? hint}
      </p>
    </div>
  );
}
