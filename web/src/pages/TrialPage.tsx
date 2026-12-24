import { useState } from 'react';

import { EnvironmentPlate } from '../components/EnvironmentPlate';
import { RulerScale, TimeRuler } from '../components/TimeRuler';
import { VerdictMark } from '../components/VerdictMark';
import { TRIAL, type TrialProgram } from '../data/trial';

/** Shared by the scale and every row, so the ruler starts at the same place everywhere. */
const COLUMNS = 'md:grid md:grid-cols-[16rem_4.5rem_1fr] md:items-center md:gap-x-6';

/** The recorded trial of the runner: what each program tried, and how it was stopped. */
export function TrialPage() {
  // One program is open at a time. The loop comes first, because it shows a limit at work.
  const [openId, setOpenId] = useState<string | null>('py-loop');

  return (
    <>
      <h1 className="text-3xl font-semibold tracking-tight">Runner trial</h1>
      <p className="mt-3 max-w-[65ch] text-muted">
        {TRIAL.programs.length} known programs, honest and hostile, each in its own sandbox. The runner gave
        every one of them the expected verdict. Recorded on {TRIAL.recordedOn}.
      </p>

      <div className="mt-10">
        <div className={`${COLUMNS} px-3`}>
          <span className="hidden md:col-span-2 md:block" />
          <RulerScale />
        </div>
        <ul>
          {TRIAL.programs.map((program) => (
            <ProgramRow
              key={program.id}
              program={program}
              open={program.id === openId}
              onToggle={() => setOpenId(program.id === openId ? null : program.id)}
            />
          ))}
        </ul>
      </div>
      <p className="mt-4 max-w-[65ch] text-sm text-muted">
        Each mark is one test. The bracket is the time limit. About 0.1 s of every time is the cost of Docker
        itself.
      </p>
    </>
  );
}

interface ProgramRowProps {
  program: TrialProgram;
  open: boolean;
  onToggle: () => void;
}

/** A row that opens to show the source code and the conditions of the run. */
function ProgramRow({ program, open, onToggle }: ProgramRowProps) {
  const { environment, timesMs, verdict } = program;
  const detailsId = `${program.id}-details`;
  return (
    <li className={`border-b border-line ${open ? 'bg-surface' : ''}`}>
      <button
        type="button"
        aria-expanded={open}
        aria-controls={detailsId}
        onClick={onToggle}
        className={`${COLUMNS} w-full px-3 py-2 text-left hover:bg-raised`}
      >
        <span className="flex items-baseline justify-between gap-4 md:block">
          <span className={open ? 'font-semibold' : ''}>{program.name}</span>{' '}
          <span className="text-sm text-muted md:block">{environment.language}</span>
        </span>
        <span className="mt-1 block md:mt-0">
          <VerdictMark verdict={verdict} />
        </span>
        <TimeRuler timesMs={timesMs} limitMs={environment.limitMs} verdict={verdict} />
      </button>
      <div id={detailsId} hidden={!open} className="px-3 pt-2 pb-6">
        <p className="max-w-[65ch]">{program.purpose}</p>
        <div className="mt-4 grid gap-6 lg:grid-cols-[1fr_24rem]">
          <pre className="self-start overflow-x-auto rounded-panel border border-line bg-page p-4 font-mono text-sm leading-6">
            {program.source}
          </pre>
          <div>
            <VerdictMark verdict={verdict} withName />
            <p className="mt-2 mb-4 font-mono text-sm">
              {timesMs.length > 0 ? timesMs.map((ms) => `${ms} ms`).join(', ') : 'No test ran'}
              {program.compileMs !== null && (
                <span className="text-muted"> after {program.compileMs} ms to compile</span>
              )}
            </p>
            <EnvironmentPlate environment={environment} />
          </div>
        </div>
      </div>
    </li>
  );
}
