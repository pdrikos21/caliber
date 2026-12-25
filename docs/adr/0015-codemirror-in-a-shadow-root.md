# ADR 0015: CodeMirror in a shadow root

Status: accepted (2026-12-25)

## Context

Candidates write programs in the browser. The first plan named Monaco, the editor of Visual Studio Code. It is several megabytes large, wants web workers of its own, and hardly works on a phone. CodeMirror 6 is a fraction of that and works with a keyboard, a screen reader and a touch screen.

Every editor of this kind adds its own styles while it runs. Our Content-Security-Policy (ADR 0014) refuses style elements, and we do not want to weaken it for one component.

## Decision

- The editor is CodeMirror 6, without a wrapper library.
- It lives in a shadow root. There it uses constructed style sheets, which the policy allows.
- It takes its colours from our design tokens, so both themes work without extra code.
- The pages of an attempt, with the editor, are a separate part of the application. It is loaded as a whole before the start, so nothing is missing if the network fails during the test.
- A draft is kept in the storage of the browser, per question and language. It is removed when the attempt is over.

## Consequences

- The policy stays as strict as before.
- Tests have to look into the shadow root to find the editor.
- There is no help from a compiler while typing. For an assessment, that is fine.
- A draft exists only in one browser. What was submitted is on the server.
- A candidate who leaves the computer before the end also leaves the draft there.
