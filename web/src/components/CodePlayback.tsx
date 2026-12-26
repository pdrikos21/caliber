import { EditorState, StateEffect, StateField } from '@codemirror/state';
import { Decoration, WidgetType, type DecorationSet } from '@codemirror/view';
import { EditorView, basicSetup } from 'codemirror';
import { useEffect, useRef } from 'react';

import type { Frame } from '../domain/playback';
import { lookOf, rootOf } from './codeLook';

/** The size never changes, or the page would jump while the text grows. */
const PLAYBACK = EditorView.theme({
  '&': { height: '24rem' },
  '.cm-scroller': { maxHeight: 'none' },
  '.cm-elsewhere': {
    backgroundColor: 'color-mix(in srgb, var(--pasted) 22%, transparent)',
    borderBottom: '2px solid var(--pasted)',
  },
  '.cm-own': { borderBottom: '2px dotted var(--muted)' },
  '.cm-place': { borderLeft: '2px solid var(--action)', marginLeft: '-1px', marginRight: '-1px' },
  '.cm-activeLine, .cm-gutterElement.cm-activeLineGutter': { backgroundColor: 'transparent' },
});
const MARKS = {
  Elsewhere: Decoration.mark({ class: 'cm-elsewhere' }),
  Own: Decoration.mark({ class: 'cm-own' }),
};

/** Shows where the candidate was writing. */
class Place extends WidgetType {
  override eq() {
    return true;
  }
  toDOM() {
    const place = document.createElement('span');
    place.className = 'cm-place';
    return place;
  }
}
const PLACE = Decoration.widget({ widget: new Place(), side: 1 });

const mark = StateEffect.define<DecorationSet>();
const marks = StateField.define<DecorationSet>({
  create: () => Decoration.none,
  update: (current, { effects, changes }) => effects.find((effect) => effect.is(mark))?.value ?? current.map(changes),
  provide: (field) => EditorView.decorations.from(field),
});

const marksOf = ({ spans, caret }: Frame): DecorationSet =>
  Decoration.set([...spans.map(({ from, to, origin }) => MARKS[origin].range(from, to)), PLACE.range(caret)], true);

/** The part in which two texts differ. A small change keeps the colours and the place of the scroll bar. */
function differenceOf(old: string, next: string) {
  const shorter = Math.min(old.length, next.length);
  let from = 0;
  while (from < shorter && old[from] === next[from]) {
    from++;
  }
  let same = 0;
  while (same < shorter - from && old[old.length - 1 - same] === next[next.length - 1 - same]) {
    same++;
  }
  return { from, to: old.length - same, insert: next.slice(from, next.length - same) };
}

interface Props {
  /** Read aloud when the code gets the focus. */
  label: string;
  /** What stands there right now. Another language needs a new editor, so give it a key as well. */
  frame: Frame;
}

/** Code that writes itself. Parts that nobody typed are marked. */
export function CodePlayback({ label, frame }: Props) {
  const place = useRef<HTMLDivElement>(null);
  const view = useRef<EditorView>(null);
  const { languageKey } = frame;

  useEffect(() => {
    const root = rootOf(place.current!);
    const editor = new EditorView({
      parent: root,
      root,
      extensions: [
        basicSetup,
        // Before the look, because the earlier one of two themes wins.
        PLAYBACK,
        lookOf(languageKey),
        marks,
        EditorState.readOnly.of(true),
        EditorView.contentAttributes.of({ 'aria-label': label }),
      ],
    });
    view.current = editor;
    return () => editor.destroy();
  }, [label, languageKey]);

  // After the effect above, so the new editor gets its text at once.
  useEffect(() => {
    const editor = view.current!;
    const old = editor.state.doc.toString();
    editor.dispatch({
      changes: old === frame.text ? undefined : differenceOf(old, frame.text),
      effects: mark.of(marksOf(frame)),
    });
    // Only the box of the code moves, and not the page around it.
    const { top, bottom } = editor.lineBlockAt(frame.caret);
    const { scrollDOM } = editor;
    if (top < scrollDOM.scrollTop || bottom > scrollDOM.scrollTop + scrollDOM.clientHeight) {
      scrollDOM.scrollTop = top - scrollDOM.clientHeight / 2;
    }
  }, [frame]);

  return <div ref={place} className="overflow-hidden rounded-panel border border-muted" />;
}
