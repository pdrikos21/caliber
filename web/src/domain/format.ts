/** How numbers and times are written, the same on every page. */

const MOMENT = new Intl.DateTimeFormat('en-GB', { dateStyle: 'long', timeStyle: 'short' });

/** A moment in the time zone of the person, for example "8 January 2027 at 18:00". */
export const formatMoment = (iso: string): string => MOMENT.format(new Date(iso));

const DAY = new Intl.DateTimeFormat('en-GB', { dateStyle: 'long' });

/** Only the day of a moment, for example "8 January 2027". */
export const formatDay = (iso: string): string => DAY.format(new Date(iso));

const TIME = new Intl.DateTimeFormat('en-GB', { timeStyle: 'medium' });

/** Only the time of a moment, for example "18:04:09". */
export const formatTime = (iso: string): string => TIME.format(new Date(iso));

/** How long something took, for example "42 ms" or "1.9 s". */
export const formatDuration = (ms: number): string => (ms < 1000 ? `${Math.round(ms)} ms` : `${(ms / 1000).toFixed(1)} s`);

/** A longer time in words, for example "8 s", "1 min 15 s" or "2 h 5 min". */
export function formatSpan(ms: number): string {
  const seconds = Math.round(ms / 1000);
  const parts =
    seconds < 3600
      ? [[Math.floor(seconds / 60), 'min'], [seconds % 60, 's']]
      : [[Math.floor(seconds / 3600), 'h'], [Math.floor((seconds % 3600) / 60), 'min']];
  return parts.flatMap(([amount, unit]) => (amount ? [`${amount} ${unit}`] : [])).join(' ') || '0 s';
}

/** Memory, for example "10.9 MB". */
export const formatMemory = (kb: number): string => `${(kb / 1024).toFixed(1)} MB`;

const POINTS = new Intl.NumberFormat('en-GB', { maximumFractionDigits: 2, useGrouping: false });

/** Points without needless zeros, for example "20" or "6.66". */
export const formatPoints = (points: number): string => POINTS.format(points);

/** A number with its noun, for example "1 question" or "7 questions". */
export const count = (amount: number, noun: string, plural = `${noun}s`): string =>
  `${amount} ${amount === 1 ? noun : plural}`;
