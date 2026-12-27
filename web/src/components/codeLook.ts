/** How code looks: in the editor, in a playback and on paper. */
import { cpp } from '@codemirror/lang-cpp';
import { java } from '@codemirror/lang-java';
import { javascript } from '@codemirror/lang-javascript';
import { python } from '@codemirror/lang-python';
import { SQLite, sql } from '@codemirror/lang-sql';
import { HighlightStyle, StreamLanguage, syntaxHighlighting, type LanguageSupport } from '@codemirror/language';
import { csharp } from '@codemirror/legacy-modes/mode/clike';
import type { Extension } from '@codemirror/state';
import { highlightCode, tagHighlighter, tags } from '@lezer/highlight';
import { EditorView } from 'codemirror';

/** What the editor knows about each language of the catalogue. Any other one is plain text. */
const LANGUAGES: Record<string, LanguageSupport | StreamLanguage<unknown>> = {
  python: python(),
  c: cpp(),
  cpp: cpp(),
  java: java(),
  // There is no newer one for C#. It knows the words of the language, but not its structure.
  csharp: StreamLanguage.define(csharp),
  javascript: javascript(),
  sql: sql({ dialect: SQLite }),
};

/** It uses the tokens of tokens.css, so it follows the theme without knowing it. */
const THEME = EditorView.theme({
  '&': { backgroundColor: 'var(--surface)', color: 'var(--ink)', fontSize: '0.875rem' },
  '&.cm-focused': { outline: '2px solid var(--action)', outlineOffset: '-1px' },
  '.cm-scroller': { fontFamily: "'IBM Plex Mono', ui-monospace, monospace", lineHeight: '1.6', maxHeight: '60vh' },
  '.cm-content': { caretColor: 'var(--action)' },
  '.cm-cursor, .cm-dropCursor': { borderLeftColor: 'var(--action)' },
  '&.cm-focused > .cm-scroller > .cm-selectionLayer .cm-selectionBackground, .cm-selectionBackground': {
    backgroundColor: 'color-mix(in srgb, var(--action) 30%, transparent)',
  },
  '.cm-activeLine, .cm-activeLineGutter': { backgroundColor: 'color-mix(in srgb, var(--raised) 60%, transparent)' },
  '.cm-gutters': { backgroundColor: 'var(--surface)', color: 'var(--muted)', borderRight: '1px solid var(--line)' },
  '.cm-panels, .cm-tooltip': { backgroundColor: 'var(--raised)', color: 'var(--ink)', borderColor: 'var(--line)' },
});

const KEYWORDS = [tags.keyword, tags.processingInstruction];
const LITERALS = [tags.string, tags.number, tags.bool, tags.null, tags.regexp];
const COLOURS = HighlightStyle.define([
  { tag: KEYWORDS, color: 'var(--keyword)' },
  { tag: LITERALS, color: 'var(--literal)' },
  { tag: tags.comment, color: 'var(--muted)' },
]);
/** The same colours as classes of the page, for code outside an editor. */
const CLASSES = tagHighlighter([
  { tag: KEYWORDS, class: 'text-keyword' },
  { tag: LITERALS, class: 'text-literal' },
  { tag: tags.comment, class: 'text-muted' },
]);

/** Colours, letters and the language with this key. An unknown language is plain text. */
export const lookOf = (languageKey: string): Extension => [LANGUAGES[languageKey] ?? [], THEME, syntaxHighlighting(COLOURS)];

/**
 * The place for an editor inside a host element. It is a shadow root, because only there an editor
 * can add its styles without a style element, which our Content-Security-Policy forbids.
 */
export const rootOf = (host: HTMLElement): ShadowRoot => host.shadowRoot ?? host.attachShadow({ mode: 'open' });

/** A piece of a line in one colour. */
export interface CodePiece {
  text: string;
  /** Classes of Tailwind. Empty for the usual colour. */
  look: string;
}

/** Splits code into lines and colours, for a place without an editor. */
export function linesOf(languageKey: string, source: string): CodePiece[][] {
  const code = source.replace(/\r\n?/g, '\n').replace(/\n+$/, '');
  const known = LANGUAGES[languageKey];
  if (!known) {
    return code.split('\n').map((text) => (text ? [{ text, look: '' }] : []));
  }
  const { parser } = 'language' in known ? known.language : known;
  const lines: CodePiece[][] = [[]];
  highlightCode(
    code,
    parser.parse(code),
    CLASSES,
    (text, look) => lines.at(-1)!.push({ text, look }),
    () => lines.push([]),
  );
  return lines;
}
