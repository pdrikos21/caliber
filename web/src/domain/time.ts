/** Time that is left, by the clock of the server. */
import type { Attempt } from '../api/types';

export const MINUTE_MS = 60_000;

/** An attempt, together with how far the clock of this computer is off. */
export interface TimedAttempt extends Attempt {
  /** Added to the time of this computer, it gives the time of the server. */
  clockOffsetMs: number;
}

/**
 * Compares the two clocks. The server wrote its time somewhere between sending and receiving, so
 * the middle is the best guess.
 */
export const withClock = (attempt: Attempt, sentAt: number, receivedAt: number): TimedAttempt => ({
  ...attempt,
  clockOffsetMs: Date.parse(attempt.serverTime) - (sentAt + receivedAt) / 2,
});

/** Milliseconds until the deadline, and 0 afterwards. */
export const timeLeft = ({ deadline, clockOffsetMs }: TimedAttempt, now: number): number =>
  deadline ? Math.max(0, Date.parse(deadline) - now - clockOffsetMs) : 0;

/** For example "1:04:09" or "4:09". A started second counts as a whole one, so 0:00 is really the end. */
export function formatTimeLeft(ms: number): string {
  const seconds = Math.ceil(ms / 1000);
  const pad = (value: number) => String(value).padStart(2, '0');
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  return hours > 0 ? `${hours}:${pad(minutes)}:${pad(seconds % 60)}` : `${minutes}:${pad(seconds % 60)}`;
}
