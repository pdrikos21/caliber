import { useCallback, useState } from 'react';
import { useParams } from 'react-router';

import type { Assessment, CatalogueLanguage } from '../api/types';
import { AssessmentQuestions } from '../components/AssessmentQuestions';
import { ButtonLink } from '../components/Button';
import { ComparisonSetting } from '../components/ComparisonSetting';
import { ConfirmAction } from '../components/ConfirmAction';
import { CriteriaSetting } from '../components/CriteriaSetting';
import { HiddenSetting } from '../components/HiddenSetting';
import { HintsSetting } from '../components/HintsSetting';
import { Invitations } from '../components/Invitations';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { PracticeSetting } from '../components/PracticeSetting';
import { RecordingSetting } from '../components/RecordingSetting';
import { RetentionSetting } from '../components/RetentionSetting';
import { SimilaritySetting } from '../components/SimilaritySetting';
import { StatusLabel } from '../components/StatusLabel';
import { STATUS, describeTime, gapsOf } from '../domain/assessments';
import { count } from '../domain/format';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/** One assessment of the own company: composing it as a draft, inviting candidates afterwards. */
export function AssessmentPage() {
  const { id = '' } = useParams();
  const { api } = useSession();
  const load = useCallback(
    () => Promise.all([api.send<Assessment>('GET', `assessments/${id}`), api.send<CatalogueLanguage[]>('GET', 'languages')]),
    [api, id],
  );
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {([assessment, languages]) => <Opened first={assessment} languages={languages} reload={reload} />}
    </LoadedContent>
  );
}

interface OpenedProps {
  first: Assessment;
  languages: CatalogueLanguage[];
  reload: () => void;
}

function Opened({ first, languages, reload }: OpenedProps) {
  const { api } = useSession();
  /** Every change answers with the whole assessment, so nothing has to be loaded again. */
  const [assessment, setAssessment] = useState(first);
  const { id, title, status, questions, totalPoints, languageIds, stamp, similarityFrom } = assessment;
  const isDraft = status === 'Draft';
  const allowed = languages.filter((language) => languageIds.includes(language.id)).map(({ displayName }) => displayName);

  const publish = async () => setAssessment(await api.send<Assessment>('POST', `assessments/${id}/publish`, { stamp }));
  const close = async () => setAssessment(await api.send<Assessment>('POST', `assessments/${id}/close`));

  return (
    <>
      <PageHeading title={title} />
      <div className="mt-4">
        <StatusLabel label={STATUS[status]} isActive={status === 'Published'} />
      </div>
      <dl className="mt-6 grid max-w-[70ch] gap-x-8 gap-y-2 sm:grid-cols-[auto_1fr]">
        <dt className="text-muted">Time</dt>
        <dd>{describeTime(assessment)}</dd>
        <dt className="text-muted">Languages</dt>
        <dd>{allowed.join(', ') || 'Every language that a question offers'}</dd>
        <dt className="text-muted">Size</dt>
        <dd>
          {count(questions.length, 'question')}, {count(totalPoints, 'point')}
        </dd>
      </dl>
      {isDraft && (
        <div className="mt-6">
          <ButtonLink look="quiet" to={`/assessments/${id}/settings`}>
            Change title, time and languages
          </ButtonLink>
        </div>
      )}

      {!isDraft && (
        <div className="mt-6 flex flex-wrap gap-3">
          <ButtonLink look="quiet" to={`/assessments/${id}/results`}>
            Results and ranking
          </ButtonLink>
          {similarityFrom !== null && (
            <ButtonLink look="quiet" to={`/assessments/${id}/similar`}>
              Similar solutions
            </ButtonLink>
          )}
        </div>
      )}
      {!isDraft && <Invitations assessment={assessment} />}

      <section aria-label="Questions" className="mt-12">
        <h2 className="text-lg font-semibold">Questions</h2>
        {questions.length === 0 ? (
          <p className="mt-4">This assessment has no questions yet.</p>
        ) : (
          <AssessmentQuestions assessment={assessment} languages={languages} onChange={setAssessment} />
        )}
        {isDraft && (
          <div className="mt-6">
            <ButtonLink look={questions.length === 0 ? 'main' : 'quiet'} to={`/assessments/${id}/add`}>
              Add questions
            </ButtonLink>
          </div>
        )}
      </section>

      <HiddenSetting assessment={assessment} onChange={setAssessment} />
      <PracticeSetting assessment={assessment} onChange={setAssessment} />
      <CriteriaSetting assessment={assessment} onChange={setAssessment} onReload={reload} />
      <HintsSetting assessment={assessment} onChange={setAssessment} />
      <ComparisonSetting assessment={assessment} onChange={setAssessment} />
      <SimilaritySetting assessment={assessment} onChange={setAssessment} />
      <RecordingSetting assessment={assessment} onChange={setAssessment} />
      <RetentionSetting assessment={assessment} onChange={setAssessment} />

      {isDraft && <Publishing assessment={assessment} onPublish={publish} onReload={reload} />}
      {status === 'Published' && (
        <section aria-label="End" className="mt-12 border-t border-line pt-6">
          <ConfirmAction action="Close the assessment" confirm="Close it now" look="quiet" onConfirm={close} onReload={reload}>
            Nobody can start any more, also with a link that you already sent. Candidates who have started may finish. You
            cannot open it again.
          </ConfirmAction>
        </section>
      )}
    </>
  );
}

interface PublishingProps {
  assessment: Assessment;
  onPublish: () => Promise<void>;
  onReload: () => void;
}

/** The end of a draft: what is missing, or the button. */
function Publishing({ assessment, onPublish, onReload }: PublishingProps) {
  const gaps = gapsOf(assessment);
  return (
    <section aria-label="Publish" className="mt-12 border-t border-line pt-6">
      <h2 className="text-lg font-semibold">Publish</h2>
      <p className="mt-1 max-w-[70ch] text-sm text-muted">Only a published assessment can have candidates.</p>
      <div className="mt-4">
        {gaps.length > 0 ? (
          <ul className="list-disc pl-5 text-limit">
            {gaps.map((gap) => (
              <li key={gap}>{gap}</li>
            ))}
          </ul>
        ) : (
          <ConfirmAction action="Publish" confirm="Publish it now" onConfirm={onPublish} onReload={onReload}>
            After that, questions, points, time, languages and what candidates hear about hidden tests stay as they are, so
            every candidate is judged in the same way. You cannot take it back.
          </ConfirmAction>
        )}
      </div>
    </section>
  );
}
