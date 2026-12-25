import { useEffect, type ReactNode } from 'react';

interface Props {
  title: string;
  /** One or two sentences below the title. */
  children?: ReactNode;
}

/** The title of a page, on the page and on the tab of the browser. */
export function PageHeading({ title, children }: Props) {
  useEffect(() => {
    document.title = `${title} | Caliber`;
  }, [title]);
  return (
    <>
      <h1 className="text-3xl font-semibold tracking-tight">{title}</h1>
      {children && <p className="mt-3 max-w-[65ch] text-muted">{children}</p>}
    </>
  );
}
