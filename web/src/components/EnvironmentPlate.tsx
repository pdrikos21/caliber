import type { Environment } from '../data/trial';

/** The conditions of a measurement, like the rating plate on an instrument. */
export function EnvironmentPlate({ environment }: { environment: Environment }) {
  const entries = [
    ['Language', environment.language],
    ['Image', environment.image],
    ['Time limit', `${environment.limitMs / 1000} s per test`],
    ['Memory limit', `${environment.memoryMb} MB, no swap`],
    ['Processes', `up to ${environment.processes}`],
    ['Network', 'none'],
  ] as const;
  return (
    <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-1 text-sm">
      {entries.map(([label, value]) => (
        <div key={label} className="contents">
          <dt className="text-muted">{label}</dt>
          <dd className="min-w-0 break-words font-mono">{value}</dd>
        </div>
      ))}
    </dl>
  );
}
