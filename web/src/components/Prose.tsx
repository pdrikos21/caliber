import { memo } from 'react';
import Markdown, { type Components } from 'react-markdown';

const codeBlock = 'mt-4 overflow-x-auto rounded-panel border border-line bg-surface p-4 font-mono text-sm leading-6';

/**
 * How each part of a text looks. Headings start one level below the title of the page. Pictures
 * are left out, because they would come from another site.
 */
const PARTS: Components = {
  h1: ({ children }) => <h2 className="mt-8 text-xl font-semibold">{children}</h2>,
  h2: ({ children }) => <h3 className="mt-6 text-lg font-semibold">{children}</h3>,
  h3: ({ children }) => <h4 className="mt-6 font-semibold">{children}</h4>,
  p: ({ children }) => <p className="mt-4">{children}</p>,
  ul: ({ children }) => <ul className="mt-4 list-disc pl-6">{children}</ul>,
  ol: ({ children }) => <ol className="mt-4 list-decimal pl-6">{children}</ol>,
  a: ({ href, children }) => (
    <a href={href} target="_blank" rel="noreferrer" className="text-action underline underline-offset-4">
      {children}
    </a>
  ),
  pre: ({ children }) => <pre className={`${codeBlock} [&_code]:bg-transparent [&_code]:p-0 [&_code]:text-sm`}>{children}</pre>,
  code: ({ children }) => <code className="rounded-panel bg-raised px-1 py-0.5 font-mono text-[0.9em]">{children}</code>,
};

/**
 * A text that an author wrote in Markdown. HTML inside it is shown as text and never becomes part
 * of the page. It is kept between two drawings, because the page around it changes with every key.
 */
export const Prose = memo(function Prose({ text }: { text: string }) {
  return (
    <div className="max-w-[70ch] [&>:first-child]:mt-0">
      <Markdown components={PARTS} disallowedElements={['img']}>
        {text}
      </Markdown>
    </div>
  );
});
