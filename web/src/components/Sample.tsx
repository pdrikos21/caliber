/** Text exactly as the program reads or prints it. */
export function Sample({ label, text }: { label: string; text: string }) {
  return (
    <div className="min-w-0">
      <p className="text-sm text-muted">{label}</p>
      <pre className="mt-1 max-h-60 overflow-auto rounded-panel border border-line bg-surface p-3 font-mono text-sm leading-6">
        {text}
      </pre>
    </div>
  );
}
