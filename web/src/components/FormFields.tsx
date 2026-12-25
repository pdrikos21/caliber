import { useId, type ComponentProps, type ReactNode } from 'react';

const boxClass = 'mt-1 w-full rounded-panel border border-muted bg-surface px-3 py-2';

interface TextAreaProps extends Omit<ComponentProps<'textarea'>, 'id' | 'className'> {
  label: string;
  hint?: string;
  /** For code and for the input of a program, where every space counts. */
  isMono?: boolean;
}

/** A labelled field for several lines. */
export function TextAreaField({ label, hint, isMono = false, ...rest }: TextAreaProps) {
  const id = useId();
  return (
    <div className="min-w-0">
      <label htmlFor={id} className="font-semibold">
        {label}
      </label>
      <textarea
        id={id}
        aria-describedby={hint ? `${id}-hint` : undefined}
        // In code, a browser must neither mark words as wrong nor break lines.
        spellCheck={!isMono}
        wrap={isMono ? 'off' : 'soft'}
        className={`${boxClass} block ${isMono ? 'font-mono text-sm leading-6' : ''}`}
        {...rest}
      />
      {hint && (
        <p id={`${id}-hint`} className="mt-1 text-sm text-muted">
          {hint}
        </p>
      )}
    </div>
  );
}

interface SelectProps extends Omit<ComponentProps<'select'>, 'id' | 'className'> {
  label: string;
  /** The options. */
  children: ReactNode;
}

/** A labelled list to choose one from. */
export function SelectField({ label, children, ...rest }: SelectProps) {
  const id = useId();
  return (
    <div>
      <label htmlFor={id} className="font-semibold">
        {label}
      </label>
      <select id={id} className={boxClass} {...rest}>
        {children}
      </select>
    </div>
  );
}

/** A box to tick, with its text on the right. */
export function CheckField({ label, ...rest }: Omit<ComponentProps<'input'>, 'type' | 'className'> & { label: ReactNode }) {
  return (
    <label className="inline-flex cursor-pointer items-baseline gap-2">
      <input type="checkbox" className="translate-y-0.5 accent-action" {...rest} />
      <span>{label}</span>
    </label>
  );
}
