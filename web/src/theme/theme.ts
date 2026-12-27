/**
 * Theme choice: dark by default, light on request, remembered per browser.
 * The theme lives in the data-theme attribute of <html>, where tokens.css reads it.
 */
import { useState } from 'react';

export type Theme = 'dark' | 'light';

const STORAGE_KEY = 'caliber.theme';

/** Reads the saved choice. Storage can be blocked by the browser, and that must not break the page. */
export function savedTheme(): Theme {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'light' ? 'light' : 'dark';
  } catch {
    return 'dark';
  }
}

/** Puts the theme on the page. main.tsx calls it before the first paint, so nothing flashes. */
export function applyTheme(theme: Theme): void {
  document.documentElement.dataset['theme'] = theme;
}

/** Paper is white, so every page is light while it is printed or saved as a PDF, and then as before. */
export function printInLight(): void {
  let before: Theme = 'dark';
  window.addEventListener('beforeprint', () => {
    before = document.documentElement.dataset['theme'] === 'light' ? 'light' : 'dark';
    applyTheme('light');
  });
  window.addEventListener('afterprint', () => applyTheme(before));
}

/** The current theme and a function that switches to the other one. */
export function useTheme(): [Theme, () => void] {
  const [theme, setTheme] = useState<Theme>(savedTheme);

  const toggle = () => {
    const next: Theme = theme === 'dark' ? 'light' : 'dark';
    setTheme(next);
    applyTheme(next);
    try {
      localStorage.setItem(STORAGE_KEY, next);
    } catch {
      // The choice still applies to this visit.
    }
  };

  return [theme, toggle];
}
