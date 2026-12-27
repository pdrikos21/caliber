import { useMemo } from 'react';

import { linesOf } from './codeLook';

interface Props {
  /** Read aloud before the code. */
  label: string;
  languageKey: string;
  source: string;
}

/**
 * Code for paper. The editor only draws the lines that fit on the screen and scrolls the others,
 * which would be missing in print. Here is every line, and a long one continues below.
 */
export function PrintedCode({ label, languageKey, source }: Props) {
  const lines = useMemo(() => linesOf(languageKey, source), [languageKey, source]);
  return (
    <div role="group" aria-label={label} className="rounded-panel border border-line py-2 font-mono text-xs leading-5">
      {lines.map((pieces, index) => (
        // The text never changes here, and neither do its lines.
        <div key={index} className="flex">
          <span aria-hidden="true" className="w-10 shrink-0 pr-3 text-right text-muted select-none">
            {index + 1}
          </span>
          <code className="min-w-0 grow pr-3 whitespace-pre-wrap [overflow-wrap:anywhere]">
            {pieces.map(({ text, look }, place) => (
              <span key={place} className={look}>
                {text}
              </span>
            ))}
            {/* An empty line needs something in it, or it has no height. */}
            {pieces.length === 0 && '\n'}
          </code>
        </div>
      ))}
    </div>
  );
}
