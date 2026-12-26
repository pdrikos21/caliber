/**
 * Proves the contrast promise of the design: text is at least 4.5:1 against every
 * background it can sit on, in both themes (WCAG 2 AA). A colour change that breaks it fails here.
 */
import { readFileSync } from 'node:fs';
import { describe, expect, test } from 'vitest';

const css = readFileSync('src/styles/tokens.css', 'utf8');

/** Reads the hex tokens of one theme block. */
function tokensOf(selector: string): Record<string, string> {
  const start = css.indexOf(`${selector} {`);
  const block = css.slice(start, css.indexOf('}', start));
  return Object.fromEntries([...block.matchAll(/--(\w+): (#[0-9a-f]{6});/g)].map((m) => [m[1], m[2]]));
}

/** Relative luminance, by the WCAG formula. */
function luminance(hex: string): number {
  const channel = (offset: number) => {
    const value = parseInt(hex.slice(offset, offset + 2), 16) / 255;
    return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
}

/** Contrast ratio of two colours, from 1 to 21. */
function contrast(a: string, b: string): number {
  const [dark, light] = [luminance(a), luminance(b)].toSorted((x, y) => x - y) as [number, number];
  return (light + 0.05) / (dark + 0.05);
}

const TEXT = ['ink', 'muted', 'action', 'accepted', 'wrong', 'limit', 'fault', 'system', 'keyword', 'literal', 'pasted'];
const BACKGROUNDS = ['page', 'surface', 'raised'];

describe.each([
  ['dark', ':root'],
  ['light', ":root[data-theme='light']"],
])('%s theme', (_, selector) => {
  const tokens = tokensOf(selector);
  test.each(TEXT)('%s is readable on every surface', (name) => {
    for (const background of BACKGROUNDS) {
      expect(contrast(tokens[name]!, tokens[background]!), `${name} on ${background}`).toBeGreaterThanOrEqual(4.5);
    }
  });
});
