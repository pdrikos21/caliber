import { useSearchParams } from 'react-router';

/**
 * What a list shows stands in the address, so the back button and a bookmark work.
 * @returns The parameters, the page, and a function that changes one parameter.
 */
export function useSearch(): { params: URLSearchParams; page: number; change: (name: string, value: string) => void } {
  const [params, setParams] = useSearchParams();

  const change = (name: string, value: string) => {
    const next = new URLSearchParams(params);
    // Another search starts at its first page.
    next.delete('page');
    if (value) {
      next.set(name, value);
    } else {
      next.delete(name);
    }
    setParams(next);
  };

  return { params, page: Math.max(1, Math.trunc(Number(params.get('page'))) || 1), change };
}
