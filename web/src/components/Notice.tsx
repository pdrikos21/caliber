import type { ReactNode } from 'react';

/** Something went wrong. A screen reader says it at once. */
export function Problem({ children }: { children: ReactNode }) {
  return (
    <div role="alert" className="border-l-4 border-wrong bg-surface px-4 py-3">
      {children}
    </div>
  );
}

/** Something worked. */
export function Success({ children }: { children: ReactNode }) {
  return (
    <div role="status" className="border-l-4 border-accepted bg-surface px-4 py-3">
      {children}
    </div>
  );
}
