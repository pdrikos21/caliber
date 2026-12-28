/** Invented people who use Caliber through its web address, as a browser does. */
import { randomUUID } from 'node:crypto';
import http from 'node:http';

export const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

/** Runs the work for every item, only so many at the same time. The answers keep their order. */
export async function each(items, atOnce, work) {
  const answers = [];
  let next = 0;
  await Promise.all(
    Array.from({ length: Math.min(atOnce, items.length) }, async () => {
      while (next < items.length) {
        const index = next++;
        answers[index] = await work(items[index], index);
      }
    }),
  );
  return answers;
}

/** The value below which this share of the numbers lies. */
export function percentile(numbers, share) {
  const sorted = [...numbers].sort((first, second) => first - second);
  return sorted[Math.min(sorted.length - 1, Math.ceil(share * sorted.length) - 1)] ?? NaN;
}
export const median = (numbers) => percentile(numbers, 0.5);

const PASSWORD = `measure-${randomUUID()}`;
const PATIENCE_MS = 30_000;

/** One person with one connection that stays open, like the page of a browser. */
export class Person {
  #agent = new http.Agent({ keepAlive: true, maxSockets: 1 });
  #address;
  token = null;

  constructor(address) {
    this.#address = address;
  }

  /** Sends a request. Returns the status, and 0 when no answer came at all. It never throws. */
  ask(method, path, body) {
    return new Promise((resolve) => {
      const started = performance.now();
      const done = (status, text = '') => {
        let data = null;
        try {
          data = text ? JSON.parse(text) : null;
        } catch {
          // A page of nginx and not an answer of the api.
        }
        resolve({ status, data, ms: performance.now() - started });
      };
      const request = http.request(
        `${this.#address}/api/${path}`,
        {
          method,
          agent: this.#agent,
          timeout: PATIENCE_MS,
          headers: {
            'Content-Type': 'application/json',
            ...(this.token ? { Authorization: `Bearer ${this.token}` } : {}),
          },
        },
        (response) => {
          let text = '';
          response.setEncoding('utf8');
          response.on('data', (part) => (text += part));
          response.on('end', () => done(response.statusCode, text));
          response.on('error', () => done(0));
        },
      );
      request.on('timeout', () => request.destroy(new Error('timeout')));
      request.on('error', () => done(0));
      request.end(body === undefined ? undefined : JSON.stringify(body));
    });
  }

  /** The same for steps that have to work. */
  async must(method, path, body) {
    const { status, data } = await this.ask(method, path, body);
    if (status < 200 || status > 299) {
      throw new Error(`${method} ${path} answered ${status} ${JSON.stringify(data)?.slice(0, 300) ?? ''}`);
    }
    return data;
  }

  leave() {
    this.#agent.destroy();
  }
}

const address = () => `m-${randomUUID().slice(0, 13)}@measure.local`;

/** The recruiter of a new company. */
export async function newRecruiter(stack) {
  const admin = new Person(stack.address);
  admin.token = (await admin.must('POST', 'auth/login', stack.admin)).accessToken;
  const company = await admin.must('POST', 'organizations', { name: `Measured ${randomUUID().slice(0, 8)}` });
  const email = address();
  const { token } = await admin.must('POST', 'recruiter-invitations', { email, organizationId: company.id });
  admin.leave();
  const recruiter = new Person(stack.address);
  const session = await recruiter.must('POST', 'recruiter-invitations/accept', { token, fullName: 'Rania', password: PASSWORD });
  recruiter.token = session.accessToken;
  recruiter.email = email;
  return recruiter;
}

/** The same person at another address, with nothing but the email and the password. Returns the status too. */
export async function signIn(stack, email) {
  const person = new Person(stack.address);
  const { status, data } = await person.ask('POST', 'auth/login', { email, password: PASSWORD });
  person.token = data?.accessToken ?? null;
  return { person, status };
}

/** Programs with the verdict that they have to get. The slow one shows whether the jobs disturb each other. */
export const PROGRAMS = {
  right: { source: 'a, b = map(int, input().split())\nprint(a + b)\n', verdict: 'Accepted', points: 10 },
  wrong: { source: 'a, b = map(int, input().split())\nprint(a + b + 1)\n', verdict: 'WrongAnswer', points: 0 },
  slow: {
    source: 'a, b = map(int, input().split())\nx = 0\nfor i in range(6_000_000):\n    x += i % 7\nprint(a + b)\n',
    verdict: 'Accepted',
    points: 10,
  },
};

/** A published assessment with one program and one multiple choice question, and with a recording. */
export async function newAssessment(recruiter) {
  const languages = await recruiter.must('GET', 'languages');
  const python = languages.find(({ key }) => key === 'python').id;
  const program = await recruiter.must('POST', 'problems/code', {
    title: 'Two numbers',
    difficulty: 'Easy',
    content: {
      statement: 'Read two numbers in one line and print their sum.',
      limits: { wallTimeMs: 2000, memoryMb: 128 },
      languageIds: [python],
      tests: [1, 2, 3].map((number) => ({ input: `${number} 2\n`, expected: `${number + 2}\n`, isHidden: number > 1 })),
    },
  });
  const choice = await recruiter.must('POST', 'problems/choice', {
    title: 'One of four',
    difficulty: 'Easy',
    content: { statement: 'Pick one.', options: [1, 2, 3, 4].map((number) => ({ text: `Option ${number}`, isCorrect: number === 2 })) },
  });
  let draft = await recruiter.must('POST', 'assessments', { title: 'Measured', durationMinutes: 180 });
  draft = await recruiter.must('POST', `assessments/${draft.id}/questions`, { problemId: program.id, points: 10 });
  draft = await recruiter.must('POST', `assessments/${draft.id}/questions`, { problemId: choice.id, points: 5 });
  draft = await recruiter.must('PUT', `assessments/${draft.id}/recording`, { events: true, writing: true });
  const { id } = await recruiter.must('POST', `assessments/${draft.id}/publish`, { stamp: draft.stamp });
  return { id, python };
}

/** A candidate whose clock runs. */
export async function newCandidate(stack, recruiter, assessment) {
  const email = address();
  const { token } = await recruiter.must('POST', `assessments/${assessment.id}/invitations`, { email, validDays: 7 });
  const candidate = new Person(stack.address);
  const session = await candidate.must('POST', 'auth/register', { email, fullName: 'Kostas', password: PASSWORD });
  candidate.token = session.accessToken;
  const attempt = await candidate.must('POST', 'invitations/accept', { token });
  candidate.path = `attempts/${attempt.id}`;
  candidate.attemptId = attempt.id;
  await candidate.must('POST', `${candidate.path}/start`, { knowsOfEvents: true, knowsOfWriting: true });
  const questions = await candidate.must('GET', `${candidate.path}/questions`);
  candidate.program = questions[0].id;
  candidate.choice = questions[1];
  candidate.python = assessment.python;
  candidate.session = randomUUID();
  candidate.chunks = 0;
  return candidate;
}

/** Ten seconds of typing, as the page sends them. */
export function record(candidate, from = 0) {
  const number = candidate.chunks++;
  return candidate.ask('POST', `${candidate.path}/activity`, {
    session: candidate.session,
    number,
    moments: [{ kind: 'Back', at: from }],
    pieces: [
      {
        number: 0,
        questionId: candidate.program,
        languageId: candidate.python,
        start: number === 0 ? { at: 0, text: '' } : null,
        edits: Array.from({ length: 25 }, (_, index) => ({ at: from + index * 300, from: 0, removed: 0, text: 'x' })),
      },
    ],
  });
}

/** Hands in a program. Returns the answer, whatever it is. */
export const submit = (candidate, program) =>
  candidate.ask('POST', `${candidate.path}/submissions`, {
    questionId: candidate.program,
    languageId: candidate.python,
    source: program.source,
  });

/** Waits until every submission is judged, or until the patience is over. Returns what the company reads. */
export async function judged(recruiter, ids, patienceMs) {
  const end = Date.now() + patienceMs;
  return each(ids, 8, async (id) => {
    for (;;) {
      const { status, data } = await recruiter.ask('GET', `results/submissions/${id}`);
      if (status === 200 && (data.status === 'Completed' || data.status === 'Failed')) {
        return data;
      }
      if (Date.now() > end) {
        return data ?? { id, status: 'Unknown' };
      }
      await wait(500);
    }
  });
}
