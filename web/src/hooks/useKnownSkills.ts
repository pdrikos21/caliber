import { useEffect, useState } from 'react';

import { useSession } from '../session/session';

/** The names of the skills that are in use already. Without them nothing is proposed, and everything else works. */
export function useKnownSkills(): readonly string[] {
  const { api } = useSession();
  const [names, setNames] = useState<readonly string[]>([]);
  useEffect(() => {
    let isCurrent = true;
    api.send<string[]>('GET', 'problems/skills').then(
      (known) => isCurrent && setNames(known),
      () => undefined,
    );
    return () => {
      isCurrent = false;
    };
  }, [api]);
  return names;
}
