/** The skills of a question, to read. Nothing at all when there are none. */
export function SkillTags({ skills }: { skills: readonly string[] }) {
  return (
    skills.length > 0 && (
      <ul aria-label="Skills" className="flex flex-wrap gap-2 text-sm">
        {skills.map((skill) => (
          <li key={skill} className="rounded-panel border border-line px-2 py-0.5 text-muted">
            {skill}
          </li>
        ))}
      </ul>
    )
  );
}
