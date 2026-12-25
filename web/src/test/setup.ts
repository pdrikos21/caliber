/** Runs around every test: each one starts with an empty page, no saved settings and nobody signed in. */
import { cleanup } from '@testing-library/react';
import { afterEach, beforeEach, vi } from 'vitest';

import { fakeApi } from './fakeApi';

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
