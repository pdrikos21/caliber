/** A state in words, with a small square in front. The words carry the meaning, not the colour. */
export function StatusLabel({ label, isActive }: { label: string; isActive: boolean }) {
  return (
    <span className="inline-flex items-center gap-2 whitespace-nowrap">
      <span aria-hidden="true" className={`size-2 ${isActive ? 'bg-action' : 'border border-muted'}`} />
      {label}
    </span>
  );
}
