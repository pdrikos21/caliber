/** Turns every way in which a request can fail into one kind of error with a readable message. */

/** A refused or failed request. The message can be shown to a person. */
export class ApiError extends Error {
  override readonly name = 'ApiError';

  constructor(
    message: string,
    /** The HTTP status, or 0 when no answer came at all. */
    readonly status: number,
    /** Our own code, for example "invitation.other_email". It never changes with the wording. */
    readonly code: string = '',
    /** Messages per field of a form, by the name of the field. */
    readonly fields: Readonly<Record<string, string>> = {},
  ) {
    super(message);
  }
}

/** The standard format "problem details", as far as we use it. */
interface ProblemDetails {
  detail?: string;
  code?: string;
  errors?: Record<string, string[]>;
}

/** For answers without a text of their own. */
const USUAL_MESSAGES: Record<number, string> = {
  400: 'Some fields are not filled in correctly.',
  401: 'Your session is over. Sign in again.',
  403: 'Your account may not do this.',
  404: 'This does not exist, or it is not yours.',
  429: 'Too many attempts. Wait a minute, then try again.',
};

/** No answer at all, or an answer from the server in between because the api is down. */
export const unreachable = () => new ApiError('Caliber cannot be reached. Check that it is running, then try again.', 0);

/** Reads the error out of an answer that is not a success. */
export async function errorFrom(response: Response): Promise<ApiError> {
  let problem: ProblemDetails = {};
  try {
    problem = (await response.json()) as ProblemDetails;
  } catch {
    // Not every answer has a body, so the usual message has to do.
  }
  // With a code of ours, the api itself says that one of its helpers is away. Without one, the api is.
  if ([502, 503, 504].includes(response.status) && !problem.code) {
    return unreachable();
  }
  const fields = Object.entries(problem.errors ?? {}).map(([name, messages]) => [fieldName(name), messages.join(' ')]);
  return new ApiError(
    problem.detail ?? USUAL_MESSAGES[response.status] ?? 'Something went wrong on the server. Try again later.',
    response.status,
    problem.code,
    Object.fromEntries(fields) as Record<string, string>,
  );
}

/** The api names a field "FullName" or "$.fullName", the form calls it "fullName". */
function fieldName(name: string): string {
  const plain = name.replace(/^\$\./, '');
  return plain.charAt(0).toLowerCase() + plain.slice(1);
}
