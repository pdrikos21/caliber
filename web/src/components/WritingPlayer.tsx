import { useEffect, useId, useMemo, useState } from 'react';

import type { AwayTime, WrittenPiece } from '../api/types';
import { count } from '../domain/format';
import { Playback } from '../domain/playback';
import { formatClock } from '../domain/time';
import { ActivityLegend, ActivityRuler } from './ActivityRuler';
import { Button } from './Button';
import { CodePlayback } from './CodePlayback';
import { CheckField } from './FormFields';

const SPEEDS = [1, 2, 4, 8, 16];
const USUAL_SPEED = 4;
/** How often the picture changes. More would only cost the battery. */
const PICTURE_MS = 40;

interface Props {
  pieces: readonly WrittenPiece[];
  /** Empty when it was not recorded. */
  away: readonly AwayTime[];
  /** When a solution was submitted, in milliseconds since the start of the attempt. */
  submitted: readonly number[];
}

/** Plays back how an answer was written, like a video. */
export function WritingPlayer({ pieces, away, submitted }: Props) {
  const speedId = useId();
  const playback = useMemo(() => new Playback(pieces), [pieces]);
  const { start, end, pastes } = playback;
  const [moment, setMoment] = useState(start);
  const [wantsToRun, setRunning] = useState(false);
  const [speed, setSpeed] = useState(USUAL_SPEED);
  const [isShort, setShort] = useState(true);
  const isRunning = wantsToRun && moment < end;

  useEffect(() => {
    if (!isRunning) {
      return;
    }
    // A busy browser is late sometimes, so the real time counts and not the number of pictures.
    let last = performance.now();
    const timer = setInterval(() => {
      const now = performance.now();
      const passed = (now - last) * speed;
      last = now;
      setMoment((current) => playback.advance(current, passed, isShort));
    }, PICTURE_MS);
    return () => clearInterval(timer);
  }, [isRunning, playback, speed, isShort]);

  const steps = playback.stepsAt(moment);
  const frame = useMemo(() => playback.frameAfter(steps), [playback, steps]);
  if (playback.isEmpty) {
    return <p className="mt-3 text-muted">Nothing was written here.</p>;
  }

  const nextPaste = pastes.find((at) => at > moment);
  const jump = (to: number) => {
    setRunning(false);
    setMoment(to);
  };
  return (
    <div className="mt-3">
      <p className="mb-3 text-sm text-muted">
        {frame.language}, from {formatClock(start)} to {formatClock(end)} of the attempt.{' '}
        {pastes.length === 0 ? 'Nothing came from elsewhere.' : `${count(pastes.length, 'paste')} from elsewhere.`}
      </p>
      <CodePlayback key={frame.languageKey} label={`Playback in ${frame.language}`} frame={frame} />
      {/* The ruler has the width of the way that the handle of the slider goes. */}
      <div className="mt-3 px-2">
        <ActivityRuler from={start} to={end} away={away} pastes={pastes} submitted={submitted} />
      </div>
      <input
        type="range"
        aria-label="Moment of the attempt"
        aria-valuetext={formatClock(moment)}
        min={start}
        max={end}
        // With steps, the last moment could not be reached. A key moves it by a hundredth now.
        step="any"
        value={moment}
        onChange={(event) => jump(event.target.valueAsNumber)}
        className="block w-full accent-action"
      />
      <div className="mt-3 flex flex-wrap items-center gap-x-6 gap-y-3">
        <Button
          onClick={() => {
            setRunning(!isRunning);
            if (moment >= end) {
              setMoment(start);
            }
          }}
        >
          {isRunning ? 'Pause' : moment >= end ? 'Play again' : 'Play'}
        </Button>
        <p className="min-w-32 font-mono">
          {formatClock(moment)} / {formatClock(end)}
        </p>
        {pastes.length > 0 && (
          <Button look="quiet" disabled={nextPaste === undefined} onClick={() => nextPaste !== undefined && jump(nextPaste)}>
            Go to the next paste
          </Button>
        )}
        <div className="flex items-center gap-2">
          <label htmlFor={speedId}>Speed</label>
          <select
            id={speedId}
            value={speed}
            onChange={(event) => setSpeed(Number(event.target.value))}
            className="rounded-panel border border-muted bg-surface px-3 py-2"
          >
            {SPEEDS.map((times) => (
              <option key={times} value={times}>
                {times}x
              </option>
            ))}
          </select>
        </div>
        <CheckField label="Shorten pauses" checked={isShort} onChange={(event) => setShort(event.target.checked)} />
      </div>
      <div className="mt-4 grid gap-2">
        {/* Most submissions follow the last change, so there is often no mark for them. */}
        <ActivityLegend
          hasAway={away.some(({ from, to }) => to > start && from < end)}
          hasSubmitted={submitted.some((at) => at >= start && at <= end)}
        />
        <p className="text-sm text-muted">
          In the code, <span className="border-b-2 border-pasted bg-pasted/22 text-ink">this</span> came from elsewhere, and{' '}
          <span className="border-b-2 border-dotted border-muted text-ink">this</span> was copied inside the assessment or put
          there by the page.
        </p>
      </div>
    </div>
  );
}
