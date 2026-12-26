import { cpp } from '@codemirror/lang-cpp';
import { java } from '@codemirror/lang-java';
import { javascript } from '@codemirror/lang-javascript';
import { python } from '@codemirror/lang-python';
import { SQLite, sql } from '@codemirror/lang-sql';
import { HighlightStyle, StreamLanguage, indentUnit, syntaxHighlighting } from '@codemirror/language';
import { csharp } from '@codemirror/legacy-modes/mode/clike';
import { EditorState, Prec, type Extension } from '@codemirror/state';
import { indentWithTab } from '@codemirror/commands';
import { keymap } from '@codemirror/view';
import { tags } from '@lezer/highlight';
import { EditorView, basicSetup } from 'codemirror';
import { useEffect, useRef } from 'react';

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

/** The editor uses the tokens of tokens.css, so it follows the theme without knowing it. */
const LOOK = EditorView.theme({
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

/** Room to write. Code that is only read takes the room that it needs. */
const ROOM = EditorView.theme({ '.cm-content, .cm-gutter': { minHeight: '20rem' } });

const COLOURS = HighlightStyle.define([
  { tag: [tags.keyword, tags.processingInstruction], color: 'var(--keyword)' },
  { tag: [tags.string, tags.number, tags.bool, tags.null, tags.regexp], color: 'var(--literal)' },
  { tag: tags.comment, color: 'var(--muted)' },
]);

interface Props {
  /** Read aloud when the editor gets the focus. */
  label: string;
  /** Key of the language in the catalogue. A change needs a new editor, so give it a key as well. */
  languageKey: string;
  value: string;
  /** Without it, the code can be read and copied but not changed. */
  onChange?: (value: string) => void;
  /** Ctrl+Enter, or Cmd+Enter on a Mac. */
  onSubmit?: () => void;
}

/**
 * A code editor with line numbers, colours and its own undo. It lives in a shadow root, because
 * only there it can add its styles without a style element, which our Content-Security-Policy forbids.
 */
export function CodeEditor({ label, languageKey, value, onChange, onSubmit }: Props) {
  const place = useRef<HTMLDivElement>(null);
  const view = useRef<EditorView>(null);
  /** The text at the start. As a change, it could be undone, and the editor would be empty. */
  const first = useRef(value);
  // The editor lives longer than one drawing of the page, so it always asks for the newest functions.
  const handlers = useRef({ onChange, onSubmit });
  useEffect(() => {
    handlers.current = { onChange, onSubmit };
  });

  const isReadOnly = onChange === undefined;
  useEffect(() => {
    const host = place.current!;
    const root = host.shadowRoot ?? host.attachShadow({ mode: 'open' });
    const editor = new EditorView({
      parent: root,
      root,
      doc: first.current,
      extensions: [
        // Before the usual keys, because they use Ctrl+Enter for a new line.
        Prec.highest(
          keymap.of([
            {
              key: 'Mod-Enter',
              run: () => {
                handlers.current.onSubmit?.();
                return true;
              },
            },
          ]),
        ),
        basicSetup,
        keymap.of([indentWithTab]),
        indentUnit.of('    '),
        LANGUAGES[languageKey] ?? [],
        LOOK,
        isReadOnly ? EditorState.readOnly.of(true) : ROOM,
        syntaxHighlighting(COLOURS),
        EditorView.contentAttributes.of({ 'aria-label': label }),
        EditorView.updateListener.of((update) => {
          if (update.docChanged) {
            handlers.current.onChange?.(update.state.doc.toString());
          }
        }),
      ],
    });
    view.current = editor;
    return () => editor.destroy();
  }, [label, languageKey, isReadOnly]);

  useEffect(() => {
    // Text from outside, such as an older submission. It is an ordinary change, so undo brings the last one back.
    const editor = view.current;
    if (editor && editor.state.doc.toString() !== value) {
      editor.dispatch({ changes: { from: 0, to: editor.state.doc.length, insert: value } });
    }
  }, [value]);

  return <div ref={place} className="overflow-hidden rounded-panel border border-muted" />;
}
