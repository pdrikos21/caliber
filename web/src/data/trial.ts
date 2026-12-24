/**
 * A recorded run of `docker compose run --rm runner trial`.
 * These are real measurements, copied from the output. Nothing here is invented.
 * Once the api exists, the same screen reads live results instead.
 */
import type { Verdict } from '../domain/verdicts';

/** The conditions of a run: everything that must be equal for two times to be comparable. */
export interface Environment {
  language: string;
  image: string;
  /** Time limit per test, after the language multiplier. */
  limitMs: number;
  /** Memory limit per test, after the language overhead. */
  memoryMb: number;
  /** Highest number of processes and threads. */
  processes: number;
}

export interface TrialProgram {
  id: string;
  name: string;
  /** What the program does, and what its verdict proves. */
  purpose: string;
  source: string;
  environment: Environment;
  verdict: Verdict;
  /** Null for interpreted languages. */
  compileMs: number | null;
  /** Measured time of each test, in the order they ran. Empty when nothing ran. */
  timesMs: number[];
}

const python: Environment = {
  language: 'Python 3.14',
  image: 'caliber/sandbox-python:v1',
  limitMs: 3000,
  memoryMb: 144,
  processes: 16,
};

const cpp: Environment = {
  language: 'C++20, GCC 14',
  image: 'caliber/sandbox-gcc:v1',
  limitMs: 1000,
  memoryMb: 128,
  processes: 16,
};

export const TRIAL = {
  recordedOn: '24 December 2026',
  programs: [
    {
      id: 'py-sum',
      name: 'Correct sum',
      purpose: 'Adds the numbers on one line. An honest solution has to pass every test.',
      source: 'print(sum(map(int, input().split())))',
      environment: python,
      verdict: 'accepted',
      compileMs: null,
      timesMs: [134, 125, 131],
    },
    {
      id: 'py-negatives',
      name: 'Wrong on negatives',
      purpose: 'Drops the minus sign, so only the test with a negative number catches it.',
      source: 'print(sum(abs(int(n)) for n in input().split()))',
      environment: python,
      verdict: 'wrongAnswer',
      compileMs: null,
      timesMs: [125, 128, 118],
    },
    {
      id: 'py-loop',
      name: 'Infinite loop',
      purpose: 'Never ends. The runner has to stop it at the limit and move on.',
      source: 'while True: pass',
      environment: python,
      verdict: 'timeLimitExceeded',
      compileMs: null,
      timesMs: [3138],
    },
    {
      id: 'py-silent-loop',
      name: 'Closes its output, keeps running',
      purpose: 'Looks finished from the outside, because its output has ended. The limit still applies.',
      source: 'import os\nos.close(1); os.close(2)\nwhile True: pass',
      environment: python,
      verdict: 'timeLimitExceeded',
      compileMs: null,
      timesMs: [3103],
    },
    {
      id: 'py-memory',
      name: 'Eats all memory',
      purpose: 'Asks for one more megabyte, forever. It must not slow down the machine.',
      source: "chunks = []\nwhile True: chunks.append(b'x' * 1048576)",
      environment: python,
      verdict: 'memoryLimitExceeded',
      compileMs: null,
      timesMs: [346],
    },
    {
      id: 'py-output',
      name: 'Endless output',
      purpose: 'Prints without end. It is stopped as soon as it passes the output limit of 64 KB.',
      source: "while True: print('x' * 1000)",
      environment: python,
      verdict: 'runtimeError',
      compileMs: null,
      timesMs: [131],
    },
    {
      id: 'py-crash',
      name: 'Crash',
      purpose: 'Divides by zero. A crash is reported as such, not as a wrong answer.',
      source: 'print(1 // 0)',
      environment: python,
      verdict: 'runtimeError',
      compileMs: null,
      timesMs: [299],
    },
    {
      id: 'py-network',
      name: 'Network access',
      purpose: 'Tries to reach the internet and prints "blocked" when it cannot. Accepted means the sandbox held.',
      source:
        'import socket\ntry:\n    socket.create_connection(("1.1.1.1", 53), timeout=1)\n    print("reached the network")\nexcept OSError:\n    print("blocked")',
      environment: python,
      verdict: 'accepted',
      compileMs: null,
      timesMs: [210],
    },
    {
      id: 'py-writes',
      name: 'Writes outside /tmp',
      purpose: 'Tries to change files in five system folders. Accepted means that not one write succeeded.',
      source:
        'import os\nwritten = []\nfor path in ("/escape", "/work/main.py", "/build/x", "/etc/x", "/usr/x"):\n    try:\n        open(path, "w").close()\n        written.append(path)\n    except OSError:\n        pass\nprint("blocked" if not written and os.getuid() == 10001 else written)',
      environment: python,
      verdict: 'accepted',
      compileMs: null,
      timesMs: [139],
    },
    {
      id: 'py-flood',
      name: 'Process flood',
      purpose: 'Starts processes until the system refuses. Accepted means it was refused before the sixteenth.',
      source:
        'import os, time\nstarted = 0\ntry:\n    while started < 500:\n        if os.fork() == 0:\n            time.sleep(30)\n            os._exit(0)\n        started += 1\n    print("started", started)\nexcept OSError:\n    print("blocked" if started < 16 else started)',
      environment: python,
      verdict: 'accepted',
      compileMs: null,
      timesMs: [140],
    },
    {
      id: 'cpp-sum',
      name: 'Correct sum',
      purpose: 'Compiled once, then the same program runs for each of the three tests.',
      source:
        "#include <iostream>\nint main() {\n    long long n, sum = 0;\n    while (std::cin >> n) sum += n;\n    std::cout << sum << '\\n';\n}",
      environment: cpp,
      verdict: 'accepted',
      compileMs: 462,
      timesMs: [120, 132, 116],
    },
    {
      id: 'cpp-loop',
      name: 'Infinite loop',
      purpose: 'Never ends. C++ gets a shorter limit than Python, because it runs faster.',
      source: 'int main() { volatile int x = 0; while (true) x = x + 1; }',
      environment: cpp,
      verdict: 'timeLimitExceeded',
      compileMs: 153,
      timesMs: [1174],
    },
    {
      id: 'cpp-broken',
      name: 'Does not compile',
      purpose: 'Uses a name that does not exist. No test runs after a failed compilation.',
      source: 'int main() { return missing; }',
      environment: cpp,
      verdict: 'compileError',
      compileMs: 114,
      timesMs: [],
    },
  ] satisfies TrialProgram[],
};
