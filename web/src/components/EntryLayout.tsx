import type { ReactNode } from 'react';

import { RulerPreview } from './RulerPreview';

/** The pages before signing in: the form on the left, what Caliber does on the right. */
export function EntryLayout({ children }: { children: ReactNode }) {
  return (
    <div className="grid gap-16 lg:grid-cols-[22rem_1fr] lg:gap-24">
      <div>{children}</div>
      <RulerPreview />
    </div>
  );
}
