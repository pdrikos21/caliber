import { useEffect, useRef, useState } from 'react';

import type { Answers } from '../api/types';
import { useSession } from '../session/session';
import { messageOf } from './useLoad';

/** What the candidate chose for one question, and whether the server has it. */
export interface Choice {
  optionId: string;
  status: 'saving' | 'saved' | 'failed';
  /** Why it could not be saved. */
  problem?: string;
}

/**
 * Saves every choice at once, so nobody loses an answer by forgetting a button.
 * @param onRefused Hears when the server refused a choice, for example because the time is over.
 */
export function useChoices(
  attemptId: string,
  saved: Answers['choices'],
  onRefused: () => void,
): [Readonly<Record<string, Choice>>, choose: (questionId: string, optionId: string) => void] {
  const { api } = useSession();
  const [choices, setChoices] = useState<Record<string, Choice>>(() =>
    Object.fromEntries(saved.map(({ questionId, optionId }) => [questionId, { optionId, status: 'saved' }])),
  );
  /** The newest choice per question while it is on its way. */
  const wanted = useRef(new Map<string, string>());

  const show = (questionId: string, choice: Choice) => setChoices((all) => ({ ...all, [questionId]: choice }));

  /** Sends one choice after the other, so an older one never arrives last. Skipped ones do not matter. */
  const save = async (questionId: string) => {
    let optionId = wanted.current.get(questionId)!;
    try {
      for (let sent = ''; sent !== optionId; optionId = wanted.current.get(questionId)!) {
        sent = optionId;
        await api.send('PUT', `attempts/${attemptId}/choices/${questionId}`, { optionId });
      }
      show(questionId, { optionId, status: 'saved' });
    } catch (error) {
      show(questionId, { optionId: wanted.current.get(questionId)!, status: 'failed', problem: messageOf(error) });
      onRefused();
    } finally {
      wanted.current.delete(questionId);
    }
  };

  const choose = (questionId: string, optionId: string) => {
    const isBusy = wanted.current.has(questionId);
    wanted.current.set(questionId, optionId);
    show(questionId, { optionId, status: 'saving' });
    if (!isBusy) {
      void save(questionId);
    }
  };

  // Closing the page now would lose a choice, so the browser asks first.
  const isUnsaved = Object.values(choices).some(({ status }) => status !== 'saved');
  useEffect(() => {
    if (!isUnsaved) {
      return;
    }
    const warn = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [isUnsaved]);

  return [choices, choose];
}
