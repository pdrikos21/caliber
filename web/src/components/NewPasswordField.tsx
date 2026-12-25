import { Field } from './Field';

/** The field for a new password, with the same limits as in the api. */
export function NewPasswordField({ problem }: { problem: string | undefined }) {
  return (
    <Field
      name="password"
      label="Password"
      type="password"
      hint="At least 12 characters. A short sentence works well."
      problem={problem}
      autoComplete="new-password"
      minLength={12}
      maxLength={128}
      required
    />
  );
}
