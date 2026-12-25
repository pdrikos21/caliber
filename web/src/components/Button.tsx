import type { ComponentProps } from 'react';
import { Link } from 'react-router';

type Look = 'main' | 'quiet';

/** One main button per page. Everything else is quiet. */
const LOOKS: Record<Look, string> = {
  main: 'bg-action font-semibold text-page hover:bg-ink',
  quiet: 'border border-muted text-ink hover:bg-raised',
};

const classOf = (look: Look) =>
  `inline-block rounded-panel px-4 py-2 text-center disabled:cursor-default disabled:opacity-60 ${LOOKS[look]}`;

/** A button that does something. Inside a form it needs type="submit". */
export function Button({ look = 'main', type = 'button', ...rest }: ComponentProps<'button'> & { look?: Look }) {
  return <button type={type} className={classOf(look)} {...rest} />;
}

/** A link that looks like a button, because it leads to another page. */
export function ButtonLink({ look = 'main', ...rest }: ComponentProps<typeof Link> & { look?: Look }) {
  return <Link className={classOf(look)} {...rest} />;
}
