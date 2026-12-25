import { count } from '../domain/format';
import { Button } from './Button';

/** Rows on one page of a long list. */
export const PAGE_SIZE = 20;

interface Props {
  /** 1 for the first page. */
  page: number;
  total: number;
  /** What the list holds, for example "question". */
  noun: string;
  /** Only for a noun that does not just get an "s". */
  plural?: string;
  onPage: (page: number) => void;
}

/** Below a long list: how many there are, and the way to the other pages. */
export function Pager({ page, total, noun, plural, onPage }: Props) {
  return (
    <div className="mt-6 flex flex-wrap items-center gap-4">
      <p className="mr-auto text-muted">{count(total, noun, plural)}</p>
      {page > 1 && (
        <Button look="quiet" onClick={() => onPage(page - 1)}>
          Previous page
        </Button>
      )}
      {page * PAGE_SIZE < total && (
        <Button look="quiet" onClick={() => onPage(page + 1)}>
          Next page
        </Button>
      )}
    </div>
  );
}
