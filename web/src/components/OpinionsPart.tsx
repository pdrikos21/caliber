import { useState } from 'react';

import { ApiError } from '../api/errors';
import type { Review, Scorecard } from '../api/types';
import { formatMoment, formatPoints } from '../domain/format';
import { isDecided, isFarApart, namesOf } from '../domain/reviews';
import { useSession } from '../session/session';
import { Button } from './Button';
import { ConfirmAction } from './ConfirmAction';
import { Success } from './Notice';
import { ScorecardForm, type ScorecardValues } from './ScorecardForm';

interface Props {
  attemptId: string;
  review: Review;
  /** True when recordings or similar solutions wait for the own scorecard. */
  hidesHints: boolean;
  onChange: (review: Review) => void;
  onReload: () => void;
}

/** The own scorecard first, and after it those of the others. */
export function OpinionsPart({ attemptId, review, hidesHints, onChange, onReload }: Props) {
  const { api } = useSession();
  const [isEditing, setEditing] = useState(false);
  const [message, setMessage] = useState('');
  const { own, others, showsOthers } = review;
  const path = `results/${attemptId}/review`;
  const isClosed = isDecided(review);
  /** Colleagues who gave grades. Who that is, everybody may know. */
  const judges = others.filter(({ isAbstention }) => !isAbstention).map(({ recruiterName }) => recruiterName);

  const handIn = async (values: ScorecardValues) => {
    const send = () => api.send<Review>('PUT', `${path}/scorecard`, { ...values, stamp: review.stamp });
    let saved: Review;
    try {
      saved = await send();
    } catch (error) {
      if (!(error instanceof ApiError) || error.code !== 'conflict') {
        throw error;
      }
      // Two first scorecards at the same moment get in each other's way. When the criteria are still
      // the ones on the screen, sending it again is all it takes.
      if ((await api.send<Review>('GET', path)).stamp !== review.stamp) {
        throw error;
      }
      saved = await send();
    }
    setMessage(own ? 'Your scorecard is changed.' : `Your scorecard is handed in. You see the others${hidesHints ? ' and all hints' : ''} now.`);
    setEditing(false);
    onChange(saved);
  };
  const abstain = async () => onChange(await api.send<Review>('POST', `${path}/abstention`));

  return (
    <section aria-label="Opinions" className="mt-6">
      {!showsOthers && judges.length > 0 && !isClosed && (
        <p className="max-w-[70ch]">
          {namesOf(judges)} {judges.length === 1 ? 'has' : 'have'} handed in already. You see the grades after you hand in your
          own, so your opinion stays your own.
        </p>
      )}
      {!showsOthers && isClosed && (
        <p className="max-w-[70ch]">
          There is a decision, so nobody hands in scorecards any more.{' '}
          {judges.length > 0 ? `${namesOf(judges)} gave grades before it.` : 'Nobody gave grades before it.'}
        </p>
      )}
      {message && (
        <div className="max-w-[70ch]">
          <Success>{message}</Success>
        </div>
      )}
      {showsOthers && <Everybody review={review} ownTitle="You" advice=" Talk about it." />}

      {((!own && !isClosed) || isEditing) && (
        <ScorecardForm
          review={review}
          submitLabel={own ? 'Save the changes' : 'Hand in'}
          onSubmit={handIn}
          onReload={onReload}
          onCancel={own ? () => setEditing(false) : undefined}
        />
      )}
      {own && !own.isAbstention && !isClosed && !isEditing && (
        <div className="mt-5">
          <Button look="quiet" onClick={() => setEditing(true)}>
            Change my scorecard
          </Button>
        </div>
      )}
      {!own && (judges.length > 0 || hidesHints) && (
        <div className="mt-6">
          <ConfirmAction
            action={judges.length > 0 ? 'Only read the others' : 'I give no grades'}
            confirm={judges.length > 0 ? 'Show me the scorecards' : 'Show me the hints'}
            look="quiet"
            onConfirm={abstain}
            onReload={onReload}
          >
            You see {[judges.length > 0 && 'all grades and comments', hidesHints && 'all hints'].filter(Boolean).join(' and ')} at
            once, but you can never give grades to this candidate yourself. Your colleagues see that you only read.
          </ConfirmAction>
        </div>
      )}
    </section>
  );
}

interface EverybodyProps {
  review: Review;
  /** What stands above the own grades. */
  ownTitle: string;
  /** A word for the people on the page, next to grades that are far apart. A report does without it. */
  advice?: string;
}

/** All grades in one table, and the comments below it. */
export function Everybody({ review, ownTitle, advice = '' }: EverybodyProps) {
  const { criteria, highestGrade, own, others, team } = review;
  const everybody = [...(own ? [{ ...own, title: ownTitle }] : []), ...others.map((other) => ({ ...other, title: other.recruiterName }))];
  const judges = everybody.filter(({ isAbstention }) => !isAbstention);
  const readers = everybody.filter(({ isAbstention }) => isAbstention);
  return (
    <>
      {judges.length === 0 ? (
        <p className="mt-4">Nobody has given grades yet.</p>
      ) : (
        // A narrow screen scrolls the table and not the whole page.
        <div className="mt-4 overflow-x-auto print:overflow-visible">
          <table className="break-inside-avoid text-left">
            <caption className="pb-2 text-left text-sm text-muted">Grades from 1 to {highestGrade}, where {highestGrade} is the best.</caption>
            <thead className="text-sm text-muted">
              <tr className="border-b border-muted align-bottom">
                <th scope="col" className="py-2 pr-6 font-normal">
                  Criterion
                </th>
                <th scope="col" className="px-3 py-2 text-right font-normal">
                  Team
                </th>
                {judges.map(({ title }, index) => (
                  // Two people can have the same name, and nobody changes the place.
                  <th key={index} scope="col" className="px-3 py-2 text-right font-normal">
                    {title}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {criteria.map(({ id, name }, index) => {
                const { average, lowest, highest } = team!.criteria[index]!;
                return (
                  <tr key={id} className="break-inside-avoid border-b border-line align-top">
                    <th scope="row" className="py-2 pr-6 font-normal">
                      {name}
                      {isFarApart(lowest, highest, highestGrade) && (
                        <span className="block text-sm text-limit">
                          Far apart, from {lowest} to {highest}.{advice}
                        </span>
                      )}
                    </th>
                    <Cell value={average} isStrong />
                    {judges.map(({ grades }, place) => (
                      <Cell key={place} value={grades?.[index] ?? null} />
                    ))}
                  </tr>
                );
              })}
              <tr className="align-top">
                <th scope="row" className="py-2 pr-6 font-semibold">
                  Weighted average
                </th>
                <Cell value={team!.average} isStrong />
                {judges.map(({ average }, place) => (
                  <Cell key={place} value={average} />
                ))}
              </tr>
            </tbody>
          </table>
        </div>
      )}
      <ul className="mt-4 grid max-w-[70ch] gap-4">
        {judges.map((judge, index) => (
          <Words key={index} judge={judge} title={judge.title} />
        ))}
      </ul>
      {readers.length > 0 && (
        <p className="mt-4 text-sm text-muted">
          Without grades, only reading: {namesOf(readers.map(({ title }) => title))}.
        </p>
      )}
    </>
  );
}

function Cell({ value, isStrong = false }: { value: number | null; isStrong?: boolean }) {
  return (
    <td className={`px-3 py-2 text-right ${value === null ? 'text-sm text-muted' : 'font-mono'} ${isStrong ? 'font-semibold' : ''}`}>
      {value === null ? 'none' : formatPoints(value)}
    </td>
  );
}

function Words({ judge: { comment, handedInAt, changedAt }, title }: { judge: Scorecard; title: string }) {
  return (
    <li>
      <p>
        <span className="font-semibold">{title}</span>{' '}
        <span className="text-sm text-muted">
          {formatMoment(handedInAt)}
          {changedAt && `, changed on ${formatMoment(changedAt)} after reading the others`}
        </span>
      </p>
      {comment && <p className="mt-1 whitespace-pre-wrap [overflow-wrap:anywhere]">{comment}</p>}
    </li>
  );
}
