# 011: Edits can't carry over to another VM

**Status**: Done. Approved by Rob on 26 December 2026.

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

- **Web**: `VmPage` starts afresh for each VM, as `ApplicationPage` does. `FocusManager` in `Providers` keeps an open dialog from leaving the next page hidden. `renderApp` gets `go` and `hiddenBehindDialog`.
- Domain, Application, Infrastructure and Api: none.

## Out of scope

- Warning people that they will lose what they typed. The form closes without asking, as on the application page.
- The review's smaller points: updates that clear left-out fields, renames logged only as "Renamed", no error screen after a crash.

## Plan changes

- **The cause of the hidden page, traced in Chromium**: Fluent's focus manager (Tabster) runs only while a component uses it. Replacing a page removes its last user, so the manager stops without undoing the `aria-hidden` it had set.
- **The fix is in one shared place, not in the two pages**: `FocusManager` in `Providers` keeps the manager running, and it then shows the page again by itself. Moving the focus as well was tried and proved unnecessary.
- **Wider than criterion 3**: the same thing happened on leaving for any other page with a dialog open (a list, for example). The shared fix covers that, so it is tested too, once from the application page and once with the column picker on the VM list.

## Risks and open questions

- `FocusManager` relies on how Fluent's focus manager starts and stops, which a Fluent upgrade could change. The tests fail if it does.

Lessons applied: never unmount an open Fluent dialog, and check it in a real browser (004); don't let a late answer land in another record (006); prove each regression test by removing the fix (009).
