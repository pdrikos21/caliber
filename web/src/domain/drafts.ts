/**
 * Code that is written but not submitted. It is kept in this browser only, so a reload or a closed
 * tab loses nothing. The storage can be blocked or full, and that must not break the page.
 */
import type { Language } from '../api/types';

export interface Draft {
  /** The language that is chosen in the editor. */
  languageId: string;
  /** The text per language, so trying another language loses nothing. */
  sources: Record<string, string>;
  /** The text that was submitted last, or an empty one. */
  submitted: string;
}

const prefixOf = (attemptId: string) => `caliber.draft.${attemptId}.`;

/** Returns the draft of a question, or null. */
export function loadDraft(attemptId: string, questionId: string): Draft | null {
  try {
    const draft = JSON.parse(localStorage.getItem(prefixOf(attemptId) + questionId) ?? 'null') as Draft | null;
    return draft?.sources ? draft : null;
  } catch {
    return null;
  }
}

export function saveDraft(attemptId: string, questionId: string, draft: Draft): void {
  try {
    localStorage.setItem(prefixOf(attemptId) + questionId, JSON.stringify(draft));
  } catch {
    // The text still lives in the page.
  }
}

/** Removes all drafts of an attempt that is over. Somebody else may use this computer next. */
export function forgetDrafts(attemptId: string): void {
  try {
    for (const key of Object.keys(localStorage).filter((name) => name.startsWith(prefixOf(attemptId)))) {
      localStorage.removeItem(key);
    }
  } catch {
    // Nothing was stored either.
  }
}

/** The text in the editor right now. */
export const sourceOf = (draft: Draft): string => draft.sources[draft.languageId] ?? '';

/** True when the candidate would lose something by handing in now. */
export function isUnsubmitted(draft: Draft | undefined, languages: Language[]): boolean {
  if (!draft) {
    return false;
  }
  const source = sourceOf(draft);
  // The code that every candidate starts with is not a work of this one.
  const given = languages.find(({ id }) => id === draft.languageId)?.starterCode;
  return source.trim() !== '' && source !== draft.submitted && source !== given;
}
