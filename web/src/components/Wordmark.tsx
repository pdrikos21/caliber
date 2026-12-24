/** The logo: the name in monospace, with a text cursor as its only ornament. */
export function Wordmark() {
  return (
    <span className="font-mono text-xl font-semibold tracking-tight">
      caliber
      {/* The underscore is decoration, so screen readers skip it. */}
      <span aria-hidden="true" className="text-action">
        _
      </span>
    </span>
  );
}
