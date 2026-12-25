import type { Output, Report } from '../api/types';
import { Sample } from './Sample';

interface Props {
  position: number;
  /** Only where the reader does not see it anyway. */
  input?: string;
  expected: string;
  printed: Report['tests'][number];
  /** Whose output it is, for example "Your output". */
  label: string;
}

/** One test that did not pass: what was expected, and what the program printed. */
export function TestOutput({ position, input, expected, printed, label }: Props) {
  const { stdout, stderr, exitCode } = printed;
  return (
    <section aria-label={`Test ${position}`} className="mt-6 grid gap-4 sm:grid-cols-2">
      {input !== undefined && (
        <div className="min-w-0 sm:col-span-2">
          <Sample label={`Test ${position}, input`} text={input} />
        </div>
      )}
      <Sample label={`Test ${position}, expected output`} text={expected} />
      <Sample label={labelOf(label, stdout)} text={stdout.text || '(nothing)'} />
      {stderr.text && (
        <div className="min-w-0 sm:col-span-2">
          <Sample label={labelOf(`Error output, exit code ${exitCode ?? 'unknown'}`, stderr)} text={stderr.text} />
        </div>
      )}
    </section>
  );
}

/** A label that says when the text is not complete. */
export const labelOf = (name: string, { isCut }: Output) => (isCut ? `${name}, only the beginning` : name);
