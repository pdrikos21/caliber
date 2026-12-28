/**
 * A second Caliber for measurements: the same images, but with its own project name, ports,
 * passwords and empty volumes. Nothing in it touches the data of the usual one.
 */
import { spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = dirname(dirname(fileURLToPath(import.meta.url)));
const PORT = '5270';
/** Given with every command. "down" removes volumes, so it must never mean the usual project. */
const PROJECT = 'caliber-measure';
/** Long enough for every rule about passwords, and different every time. */
const secret = () => `${randomBytes(18).toString('hex')}aA1!`;

/** Runs a command and returns what it printed. */
export function run(command, args, env = {}) {
  return new Promise((resolve, reject) => {
    const child = spawn(command, args, { cwd: ROOT, env: { ...process.env, ...env } });
    let text = '';
    child.stdout.on('data', (part) => (text += part));
    child.stderr.on('data', (part) => (text += part));
    child.on('error', reject);
    child.on('close', (code) =>
      code === 0 ? resolve(text) : reject(new Error(`${command} ${args.join(' ')} ended with ${code}:\n${text.slice(-1500)}`)),
    );
  });
}

export class Stack {
  address = `http://127.0.0.1:${PORT}`;
  admin = { email: 'admin@measure.local', password: secret() };
  // Variables of the process win over the file .env, so none of the real passwords is used.
  #env = {
    WEB_PORT: PORT,
    API_PORT: '5180',
    SQL_PORT: '14430',
    MONGO_PORT: '27118',
    REDIS_PORT: '6480',
    SQL_SA_PASSWORD: secret(),
    MONGO_ROOT_USER: 'measure',
    MONGO_ROOT_PASSWORD: secret(),
    REDIS_PASSWORD: secret(),
    JWT_SIGNING_KEY: randomBytes(32).toString('base64'),
    ADMIN_EMAIL: this.admin.email,
    ADMIN_PASSWORD: this.admin.password,
    DEMO_DATA: 'false',
    RUNNER_PARALLEL: '2',
  };

  /** Runs a command of Compose for this copy, and only for this one. */
  compose(...args) {
    return run('docker', ['compose', '-p', PROJECT, '-f', 'docker-compose.yml', '-f', 'measure/compose.yml', ...args], this.#env);
  }

  /** Starts everything from the images that exist already. */
  up() {
    return this.compose('up', '-d', '--no-build', '--wait');
  }

  /** Removes everything again, the data as well. */
  down() {
    return this.compose('down', '--volumes', '--remove-orphans', '--timeout', '5');
  }

  /** Starts the runner again with another number of jobs at the same time. */
  async setParallel(jobs) {
    this.#env.RUNNER_PARALLEL = String(jobs);
    await this.compose('up', '-d', '--no-build', '--no-deps', '--wait', 'runner');
  }

  /** Ends a service at once, like a power cut. It gets no chance to finish anything. */
  kill(service) {
    return this.compose('kill', service);
  }

  /** Lets a service hang: it is still there, but it answers nothing any more. */
  freeze(service) {
    return this.compose('pause', service);
  }

  thaw(service) {
    return this.compose('unpause', service);
  }

  /** Starts it again, and returns when it says that it is healthy. */
  start(service) {
    return this.compose('up', '-d', '--no-build', '--no-deps', '--wait', service);
  }

  /** Empties Redis, as if its disk was gone. */
  forgetQueue() {
    return this.compose('exec', '-T', 'redis', 'redis-cli', 'flushall');
  }

  /** Memory of every service in MB, at this moment. */
  async memory() {
    const text = await run('docker', ['stats', '--no-stream', '--format', '{{.Name}} {{.MemUsage}}']);
    const units = { KiB: 1 / 1024, MiB: 1, GiB: 1024 };
    return Object.fromEntries(
      [...text.matchAll(/^caliber-measure-(\w+)-1 ([\d.]+)(KiB|MiB|GiB)/gm)].map(([, name, amount, unit]) => [
        name,
        Math.round(amount * units[unit]),
      ]),
    );
  }

  /** Sandboxes that nobody removed. */
  async leftovers() {
    const text = await run('docker', ['ps', '-aq', '--filter', 'label=caliber.sandbox']);
    return text.split('\n').filter(Boolean).length;
  }
}

/** The usual Caliber, which would take processor time and memory away. */
export const usual = {
  async isRunning() {
    return (await run('docker', ['ps', '-q', '--filter', 'label=com.docker.compose.project=caliber'])).trim() !== '';
  },
  /** Returns whether there was anything to stop. */
  async stop() {
    const wasRunning = await this.isRunning();
    if (wasRunning) {
      await run('docker', ['compose', 'stop']);
    }
    return wasRunning;
  },
  start: () => run('docker', ['compose', 'up', '-d', '--no-build', '--wait']),
};
