import type { ComponentType } from 'react';

import { useLoad } from '../hooks/useLoad';
import { LoadedContent } from './LoadedContent';

interface Props {
  /** Fetches the code of the page. Has to be the same function every time. */
  load: () => Promise<ComponentType>;
}

/** A page whose code is fetched when somebody opens it. A failure offers another try. */
export function LazyPage({ load }: Props) {
  const [page, reload] = useLoad(load);
  return (
    <LoadedContent content={page} reload={reload}>
      {(Page) => <Page />}
    </LoadedContent>
  );
}
