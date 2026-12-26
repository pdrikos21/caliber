import { useState } from 'react';

import type { AssessmentQuestion } from '../api/types';
import { Button } from './Button';
import { SkillField } from './SkillField';

interface Props {
  question: AssessmentQuestion;
  isPending: boolean;
  onSave: (skills: string[]) => void;
  onCancel: () => void;
}

/** The skills of a question in one assessment. The question itself keeps its own. */
export function QuestionSkills({ question, isPending, onSave, onCancel }: Props) {
  const [skills, setSkills] = useState(question.skills);
  return (
    <form
      aria-label={`Skills of question ${question.position}`}
      className="mt-4 max-w-xl border-l border-line pl-6"
      onSubmit={(event) => {
        event.preventDefault();
        onSave(skills);
      }}
    >
      <SkillField
        label="Skills in this assessment"
        hint="Up to 5. They group the results and change no points, so you can change them at any time. Candidates never see them."
        skills={skills}
        onChange={setSkills}
      />
      <div className="mt-6 flex flex-wrap gap-3">
        <Button type="submit" disabled={isPending}>
          Save skills
        </Button>
        <Button look="quiet" onClick={onCancel}>
          Cancel
        </Button>
      </div>
    </form>
  );
}
