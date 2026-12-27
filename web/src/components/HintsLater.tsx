/** Stands where a recording would be, until the person who reads has judged the candidate. */
export function HintsLater({ isOver }: { isOver: boolean }) {
  return (
    <p className="mt-3 max-w-[70ch]">
      There is a recording. It opens {isOver ? 'after your own scorecard' : 'when the candidate has finished and you have handed in your own scorecard'}
      , so you read the answers without it in mind.
    </p>
  );
}
