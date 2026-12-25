import { useEffect, useState } from 'react';

import { MINUTE_MS, formatTimeLeft, timeLeft, type Countdown } from '../domain/time';

/** When the remaining time is announced to people who do not see the clock, in minutes. */
const ANNOUNCED = [1, 5, 10];
/** From here on the clock changes its colour: five minutes, or the last quarter of a short time. */
const shortOf = (durationMinutes: number) => Math.min(5, durationMinutes / 4) * MINUTE_MS;

interface Props {
  countdown: Countdown;
  /** Called after the time is over, and again every second until there is something else to count. */
  onOver: () => void;
}

/** The time that is left, and the same on a ruler. */
export function TimeLeft({ countdown, onOver }: Props) {
  const { label, durationMinutes } = countdown;
  const [now, setNow] = useState(Date.now);
  const left = timeLeft(countdown, now);
  const isOver = left === 0;

  useEffect(() => {
    // Twice per second, so the clock never skips a second that somebody could see.
    const timer = setInterval(() => setNow(Date.now()), 500);
    return () => clearInterval(timer);
  }, []);

  useEffect(() => {
    if (!isOver) {
      return;
    }
    // Only the server decides that the time is over, and its clock may be a moment behind.
    const timer = setInterval(onOver, 1000);
    return () => clearInterval(timer);
  }, [isOver, onOver]);

  // A question of two minutes starts with less than five, so that is no news.
  const announced = ANNOUNCED.find((minutes) => minutes < durationMinutes && left <= minutes * MINUTE_MS);
  return (
    <div className="grid gap-x-8 gap-y-2 sm:grid-cols-[auto_1fr] sm:items-center">
      <p>
        <span className="mr-2 text-sm text-muted">{label}</span>{' '}
        <span role="timer" className={`font-mono text-2xl font-semibold ${left <= shortOf(durationMinutes) ? 'text-limit' : ''}`}>
          {formatTimeLeft(left)}
        </span>
      </p>
      <Ruler durationMinutes={durationMinutes} left={left} />
      <p role="status" className="sr-only">
        {announced && !isOver && `Less than ${announced} ${announced === 1 ? 'minute' : 'minutes'} left.`}
      </p>
    </div>
  );
}

/** From the start on the left to the deadline on the right, with a mark for now. */
function Ruler({ durationMinutes, left }: { durationMinutes: number; left: number }) {
  const step = durationMinutes <= 10 ? 1 : durationMinutes <= 60 ? 5 : durationMinutes <= 180 ? 10 : 30;
  const ticks = Array.from({ length: Math.floor(durationMinutes / step) + 1 }, (_, index) => index * step);
  const passed = `${100 - Math.min(100, (left / (durationMinutes * MINUTE_MS)) * 100)}%`;
  return (
    <div aria-hidden="true" className="relative h-5">
      <span className="absolute inset-x-0 top-1/2 h-px bg-muted" />
      {ticks.map((minutes) => (
        <span
          key={minutes}
          className="absolute top-1/2 h-1.5 w-px bg-muted"
          style={{ left: `${(minutes / durationMinutes) * 100}%` }}
        />
      ))}
      <span className="absolute top-1/2 right-0 h-0.5 -translate-y-1/2 bg-action" style={{ left: passed }} />
      <span className="absolute inset-y-0 w-0.5 bg-action" style={{ left: passed }} />
      {/* The deadline, drawn like the time limit of a program. */}
      <span className="absolute inset-y-0 right-0 w-1.5 border-y border-r border-muted" />
    </div>
  );
}
