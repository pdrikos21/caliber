import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';

import type { AuthoredQuestion, CatalogueLanguage, Difficulty, ProblemKind } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { ChoiceFields } from '../components/ChoiceFields';
import { CodeFields } from '../components/CodeFields';
import { Field } from '../components/Field';
import { SelectField, TextAreaField } from '../components/FormFields';
import { Problem } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { Prose } from '../components/Prose';
import { SkillField } from '../components/SkillField';
import {
  DIFFICULTIES,
  contentOf,
  draftOf,
  emptyDraft,
  isSame,
  pathOf,
  type QuestionDraft,
} from '../domain/questions';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';

interface Props {
  kind: ProblemKind;
  /** The question that is changed or copied, or null for an empty form. */
  source: AuthoredQuestion | null;
  /** True when a new question is created, also from another one. */
  isCopy: boolean;
  /** Languages that can answer this kind of question right now. */
  languages: CatalogueLanguage[];
}

/** The form for a question, new or not. */
export function QuestionEditor({ kind, source, isCopy, languages }: Props) {
  const { api } = useSession();
  const navigate = useNavigate();
  const [submission, run] = useSubmit();
  /** The question as the server has it. It changes when only a part could be saved. */
  const [stored, setStored] = useState(isCopy ? null : source);
  const [draft, setDraft] = useState<QuestionDraft>(() => {
    const first = source ? draftOf(source, languages) : emptyDraft(languages);
    return source && isCopy ? { ...first, title: `${first.title.slice(0, 190)} (copy)` } : first;
  });
  const [first, setFirst] = useState(draft);
  const change = (changes: Partial<QuestionDraft>) => setDraft((last) => ({ ...last, ...changes }));

  // Closing the page now would lose the work, so the browser asks first.
  const isChanged = !isSame(draft, first);
  useEffect(() => {
    if (!isChanged) {
      return;
    }
    const warn = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [isChanged]);

  const save = async () => {
    const { title, difficulty, skills } = draft;
    const content = contentOf(draft, kind);
    let saved = stored;
    if (!saved) {
      saved = await api.send<AuthoredQuestion>('POST', `problems/${pathOf(kind)}`, { title, difficulty, skills, content });
    } else {
      // The content goes first, because only it can collide with a colleague. Without a change it
      // is not sent at all, or a new title alone would create a new version.
      if (!isSame(content, contentOf(first, kind))) {
        const { id, stamp } = saved;
        saved = await api.send<AuthoredQuestion>('PUT', `problems/${id}/${pathOf(kind)}`, { stamp, content });
        // If the next request fails, another try must not send the old stamp again.
        setStored(saved);
        setFirst({ ...draft, title: first.title, difficulty: first.difficulty, skills: first.skills });
      }
      if (title !== first.title || difficulty !== first.difficulty || !isSame(skills, first.skills)) {
        await api.send('PUT', `problems/${saved.id}`, { title, difficulty, skills });
      }
    }
    await navigate(`/questions/${saved.id}`, { state: { isSaved: true } });
  };

  return (
    <>
      <PageHeading title={headingOf(kind, stored)}>
        {stored?.isFrozen &&
          `A published assessment uses version ${stored.version}. It keeps that version, and your change becomes version ${stored.version + 1}.`}
      </PageHeading>
      <form
        className="mt-8"
        onSubmit={(event) => {
          event.preventDefault();
          void run(save);
        }}
      >
        <div className="grid max-w-3xl gap-6 sm:grid-cols-[1fr_12rem]">
          <Field
            name="title"
            label="Title"
            required
            maxLength={200}
            value={draft.title}
            problem={submission.fields['title']}
            onChange={(event) => change({ title: event.target.value })}
          />
          <SelectField
            label="Difficulty"
            value={draft.difficulty}
            onChange={(event) => change({ difficulty: event.target.value as Difficulty })}
          >
            {DIFFICULTIES.map((difficulty) => (
              <option key={difficulty}>{difficulty}</option>
            ))}
          </SelectField>
        </div>
        <div className="mt-6 max-w-3xl">
          <SkillField
            label="Skills"
            hint="What the question asks for, up to 5, for example SQL or Testing. They group the results, and candidates never see them."
            skills={draft.skills}
            onChange={(skills) => change({ skills })}
          />
        </div>

        <div className="mt-8 grid gap-8 lg:grid-cols-2">
          <TextAreaField
            label="Question"
            hint="Markdown: **bold**, `code`, lists with a dash, and an example with four spaces in front of each line."
            required
            rows={14}
            maxLength={20_000}
            value={draft.statement}
            onChange={(event) => change({ statement: event.target.value })}
          />
          <section aria-label="Preview" className="min-w-0">
            <h2 className="font-semibold">As candidates see it</h2>
            <div className="mt-1 max-h-[26rem] overflow-y-auto border-l border-line pl-6">
              {draft.statement.trim() ? (
                <Prose text={draft.statement} />
              ) : (
                <p className="text-muted">Your text appears here while you write.</p>
              )}
            </div>
          </section>
        </div>

        {kind === 'MultipleChoice' ? (
          <ChoiceFields draft={draft} onChange={change} />
        ) : (
          <CodeFields kind={kind} draft={draft} languages={languages} onChange={change} />
        )}

        {submission.problem && (
          <div className="mt-8 max-w-[70ch]">
            <Problem>
              The question is not saved. {submission.problem} {Object.values(submission.fields).join(' ')}
            </Problem>
          </div>
        )}
        <div className="mt-10 flex flex-wrap items-center gap-4">
          <Button type="submit" disabled={submission.isPending}>
            Save question
          </Button>
          <ButtonLink look="quiet" to={source ? `/questions/${source.id}` : '/questions'}>
            Cancel
          </ButtonLink>
        </div>
      </form>
    </>
  );
}

const NEW: Record<ProblemKind, string> = {
  Stdio: 'New program question',
  Sql: 'New SQL question',
  MultipleChoice: 'New multiple choice question',
};

const headingOf = (kind: ProblemKind, stored: AuthoredQuestion | null): string =>
  stored ? `Change "${stored.title}"` : NEW[kind];
