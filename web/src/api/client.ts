import type { Account, Session } from './types';
import { ApiError, errorFrom, unreachable } from './errors';

type Method = 'GET' | 'POST' | 'PUT' | 'DELETE';

/** Every tab uses the same name, so only one of them renews the session at a time. */
const RENEWAL_LOCK = 'caliber.renewal';

/**
 * Every request to the api goes through here. The access token lives only in this object: no
 * other script can read it from a storage, and it is gone after a reload. The browser keeps the
 * refresh token in a cookie that no script can read at all.
 */
export class ApiClient {
  #accessToken: string | null = null;
  #account: Account | null = null;
  /** The renewal that is on its way. Ten requests that fail together renew the session once. */
  #renewal: Promise<Account | null> | null = null;
  readonly #onAccount: (account: Account | null) => void;

  /** @param onAccount Hears who is signed in, or null when the session is over. */
  constructor(onAccount: (account: Account | null) => void) {
    this.#onAccount = onAccount;
  }

  /** Signs in, registers or accepts an invitation. All three answer with a session. */
  async enter(path: 'auth/login' | 'auth/register' | 'recruiter-invitations/accept', body: object): Promise<void> {
    this.#use((await this.#request('POST', path, body)) as Session);
  }

  /** Ends the session, here and on the server. */
  async signOut(): Promise<void> {
    await this.#request('POST', 'auth/logout');
    this.#use(null);
  }

  /**
   * Asks for a new access token with the cookie. A page does this after a reload, and send() when
   * the token has expired. Returns null when the person has to sign in again.
   */
  renew(): Promise<Account | null> {
    this.#renewal ??= this.#renewOnce().finally(() => {
      this.#renewal = null;
    });
    return this.#renewal;
  }

  /**
   * Sends a request as the signed-in person.
   * @param options With keepalive, the browser finishes the request also when the page is closed meanwhile.
   */
  async send<T>(method: Method, path: string, body?: object, options?: { keepalive: boolean }): Promise<T> {
    const sender = this.#account?.id;
    try {
      return (await this.#request(method, path, body, options)) as T;
    } catch (error) {
      // An access token works for ten minutes, so this is an ordinary moment and not a failure.
      if (!(error instanceof ApiError) || error.status !== 401) {
        throw error;
      }
      const account = await this.renew();
      // Another tab may have signed in somebody else. This request was not meant for that person.
      if (account === null || account.id !== sender) {
        throw error;
      }
      return (await this.#request(method, path, body, options)) as T;
    }
  }

  async #renewOnce(): Promise<Account | null> {
    const ask = async () => (await this.#request('POST', 'auth/refresh')) as Session;
    try {
      // A refresh token works once. Two tabs that send the same one would end the session.
      this.#use(await ('locks' in navigator ? navigator.locks.request(RENEWAL_LOCK, ask) : ask()));
    } catch (error) {
      if (!(error instanceof ApiError) || error.status !== 401) {
        throw error;
      }
      this.#use(null);
    }
    return this.#account;
  }

  #use(session: Session | null): void {
    this.#accessToken = session?.accessToken ?? null;
    this.#account = session?.account ?? null;
    this.#onAccount(this.#account);
  }

  async #request(method: Method, path: string, body?: object, options?: { keepalive: boolean }): Promise<unknown> {
    const headers = new Headers();
    if (body) {
      headers.set('Content-Type', 'application/json');
    }
    if (this.#accessToken) {
      headers.set('Authorization', `Bearer ${this.#accessToken}`);
    }
    let response: Response;
    try {
      response = await fetch(`/api/${path}`, { method, headers, body: body ? JSON.stringify(body) : null, ...options });
    } catch {
      throw unreachable();
    }
    if (!response.ok) {
      throw await errorFrom(response);
    }
    // 202 means that the work follows later, 204 that there is nothing to say. Neither has a body.
    return response.status === 202 || response.status === 204 ? undefined : response.json();
  }
}
