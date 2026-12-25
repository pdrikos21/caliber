/** Runs around every test: each one starts with an empty page, no saved settings and nobody signed in. */
import { cleanup } from '@testing-library/react';
import { afterEach, beforeEach, vi } from 'vitest';

import { fakeApi } from './fakeApi';

beforeEach(() => {
  fakeApi({});
});

afterEach(() => {
  cleanup();
  localStorage.clear();
  vi.unstubAllGlobals();
});
