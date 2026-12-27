/** Runs around every test: each one starts with an empty page, no saved settings and nobody signed in. */
import { cleanup, configure } from '@testing-library/react';
import { afterEach, beforeEach, vi } from 'vitest';

import { fakeApi } from './fakeApi';

// The first test of a file also waits until the pages and the editor are loaded, and a busy computer
// needs far more than the usual second for that. A test goes on at once when it finds what it waits for.
configure({ asyncUtilTimeout: 30_000 });

// jsdom draws nothing, so it cannot measure text either. The editor asks for it all the same.
Range.prototype.getClientRects = () => [] as unknown as DOMRectList;

beforeEach(() => {
  fakeApi({});
});

afterEach(() => {
  cleanup();
  localStorage.clear();
  vi.unstubAllGlobals();
});
