/** How code looks, in the editor and in a playback. */
import { cpp } from '@codemirror/lang-cpp';
import { java } from '@codemirror/lang-java';
import { javascript } from '@codemirror/lang-javascript';
import { python } from '@codemirror/lang-python';
import { SQLite, sql } from '@codemirror/lang-sql';
import { HighlightStyle, StreamLanguage, syntaxHighlighting } from '@codemirror/language';
import { csharp } from '@codemirror/legacy-modes/mode/clike';
import type { Extension } from '@codemirror/state';
import { tags } from '@lezer/highlight';
import { EditorView } from 'codemirror';

/** What the editor knows about each language of the catalogue. Any other one is plain text. */
const LANGUAGES: Record<string, Extension> = {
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

const COLOURS = HighlightStyle.define([
  { tag: [tags.keyword, tags.processingInstruction], color: 'var(--keyword)' },
  { tag: [tags.string, tags.number, tags.bool, tags.null, tags.regexp], color: 'var(--literal)' },
  { tag: tags.comment, color: 'var(--muted)' },
]);

/** Colours, letters and the language with this key. An unknown language is plain text. */
export const lookOf = (languageKey: string): Extension => [LANGUAGES[languageKey] ?? [], THEME, syntaxHighlighting(COLOURS)];

/**
 * The place for an editor inside a host element. It is a shadow root, because only there an editor
 * can add its styles without a style element, which our Content-Security-Policy forbids.
 */
export const rootOf = (host: HTMLElement): ShadowRoot => host.shadowRoot ?? host.attachShadow({ mode: 'open' });
