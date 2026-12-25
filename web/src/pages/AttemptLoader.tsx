import { LoadedContent } from '../components/LoadedContent';
import { useLoad } from '../hooks/useLoad';

/**
 * The editor is by far the largest part of the application, and only candidates need it. It is
 * loaded as a whole before the start, so nothing is missing if the network fails during the test.
 */
const loadPage = async () => (await import('./AttemptPage')).AttemptPage;

/** Loads the pages of an attempt, then shows them. */
export function AttemptLoader() {
  const [page, reload] = useLoad(loadPage);
  return (
    <LoadedContent content={page} reload={reload}>
      {(AttemptPage) => <AttemptPage />}
    </LoadedContent>
  );
}
