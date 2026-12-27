import { VERDICTS, type Verdict } from '../domain/verdicts';

/** One 16x16 stroke symbol per verdict. Shape and code carry the meaning, colour only helps. */
const SYMBOLS: Record<Verdict, string> = {
  accepted: 'M3 8.5l3.2 3.2L13 5', // tick
  visiblePassed: 'M2 8.5l3 3L10.5 6M12.5 11.5h2', // tick, and something is left
  wrongAnswer: 'M4 4l8 8M12 4l-8 8', // cross
  timeLimitExceeded: 'M8 2.5a5.5 5.5 0 1 0 0 11a5.5 5.5 0 0 0 0-11M8 5v3.2l2 1.6', // clock
  memoryLimitExceeded: 'M4.5 4.5h7v7h-7zM6.5 2v2.5M9.5 2v2.5M6.5 11.5V14M9.5 11.5V14', // chip
  runtimeError: 'M8 2.5v7M8 12.6v.8', // exclamation mark
  compileError: 'M6 4L2.5 8L6 12M10 4l3.5 4L10 12', // code brackets
  skipped: 'M3 4.5l5 3.5l-5 3.5zM12.5 4.5v7', // jump to the end
  systemError: 'M3 8h10', // dash: nothing was judged
};

interface Props {
  verdict: Verdict;
  /** Shows the full name next to the code. Without it, the name is still read aloud. */
  withName?: boolean;
}

export function VerdictMark({ verdict, withName = false }: Props) {
  const { code, name, textClass } = VERDICTS[verdict];
  return (
    <span className={`inline-flex items-center gap-2 ${textClass}`}>
      <svg
        aria-hidden="true"
        viewBox="0 0 16 16"
        className="size-4 shrink-0"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.75"
      >
        <path d={SYMBOLS[verdict]} />
      </svg>
      <span className="font-mono text-sm font-semibold">{code}</span>
      <span className={withName ? 'text-sm' : 'sr-only'}>{name}</span>
    </span>
  );
}
