# 011: Edits can't carry over to another VM

**Status**: Planned

## Goal

A form or dialog opened for one VM closes when you move to another VM through the browser history, so nothing entered for the first can be saved to the second.

## What was found

Reproduced on 26 December 2026 with a throwaway test: open VM A, then VM B, go back to A, choose Edit name, go forward to B. The form stays open with A's name, and Save sends that name to B.

- It needs both VMs to be in the browser's cache. Otherwise the loading state closes the form.
- Dialogs stay open too. **Add software** would install on B. **Delete VM** changes to name B, though B's name must still be typed to confirm.
- The application page starts afresh for each application (`key={id}`), which prevents this. The same one-line fix on the VM page closes the form, but if a dialog was open, the page behind it stays `aria-hidden`, so screen readers can't read it. The application page's code has the same pattern, so it is expected to have this problem too.

## Domain impact

None. Web only.

## Acceptance criteria

1. Moving from VM A to VM B through the browser history closes any open section form on A. B shows its own values, and starting an edit there begins from B's values.
2. The same move closes any open dialog on the VM page. Nothing typed for A is sent to B.
3. After such a move with a dialog open, the new page is not left hidden from screen readers. This holds for the VM page and the application page.

## Test plan

Written first, and seen to fail. `renderApp` gets a way to go back and forward in the history.

- **Web** (`VmPage.test.tsx`): a section form open during the move (1); Add software open during the move, then the page's accessibility (2, 3).
- **Web** (`ApplicationPage.test.tsx`): a dialog open during the move, then the page's accessibility (3).
- **By hand**, in Chromium against the running app: the same moves, because jsdom only sometimes shows the hidden page (lesson from 004).

## Changes by layer

- **Web**: `VmPage` starts afresh for each VM, as `ApplicationPage` does. Both pages let open dialogs close properly before the new record replaces the old, in one shared helper or component. The Do step settles which, once the cause is traced in a real browser.
- Domain, Application, Infrastructure and Api: none.

## Out of scope

- Warning people that they will lose what they typed. The form closes without asking, as on the application page.
- The review's smaller points: updates that clear left-out fields, renames logged only as "Renamed", no error screen after a crash.

## Risks and open questions

- If the hidden page turns out to happen only in jsdom, criterion 3 needs no code and the plan will say so.

Lessons applied: never unmount an open Fluent dialog, and check it in a real browser (004); don't let a late answer land in another record (006); prove each regression test by removing the fix (009).
