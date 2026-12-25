import { render } from '@testing-library/react';
import { MemoryRouter } from 'react-router';

import { App } from '../App';

/** Renders the whole application at one address. */
export const openPage = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  );
