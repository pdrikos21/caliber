/** What a report about a candidate can contain. The choice stands in the address, so a bookmark keeps it. */

/** The parts that somebody can leave out, in the order of the report. */
export const PARTS = {
  name: {
    label: 'Name and email address',
    hint: 'Without them, somebody can judge who does not know the person. Comments and code can still contain the name.',
  },
  others: { label: 'Compared with the others', hint: 'The share of the other finished candidates who have fewer points.' },
  skills: { label: 'Points per skill', hint: 'Only when the questions name skills.' },
  answers: { label: 'Answers', hint: 'The submission that counts for each question, with its code.' },
  team: { label: 'Opinions of the team', hint: 'Grades and comments. Leave them out when the candidate gets the report.' },
  decision: { label: 'Decision', hint: 'With its reason, and the earlier ones. Leave it out in that case too.' },
} as const;

export type Part = keyof typeof PARTS;

const ALL = Object.keys(PARTS) as Part[];

/** The parts of a report, from the word "without" in the address. Everything else in there is ignored. */
export function partsOf(params: URLSearchParams): Part[] {
  const without = (params.get('without') ?? '').split(',');
  return ALL.filter((part) => !without.includes(part));
}

/** Switches one part on or off. The order stays the one of the report. */
export const switched = (parts: readonly Part[], part: Part): Part[] =>
  ALL.filter((other) => (other === part ? !parts.includes(part) : parts.includes(other)));

/** What stands after "without" in the address. Null when nothing is left out. */
export const withoutOf = (parts: readonly Part[]): string | null =>
  ALL.filter((part) => !parts.includes(part)).join(',') || null;
