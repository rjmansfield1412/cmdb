# PDCA lessons

Lessons learned at the end of each PDCA cycle. The Plan step reads this file before planning; the Act step adds to it. Keep entries short, concrete and current: merge duplicates and delete lessons that no longer apply.

<!-- Format: - **<topic>**: <what to do differently> (from <plan id>) -->

- **Value objects with custom equality in EF Core**: when a value object's `Equals` is looser than its stored value (for example case-insensitive), give the property a strict `ValueComparer`, or EF Core will silently skip updates. Add a "change only the case and reload" test. (from 001)
- **Keep plan text in step with the code**: when the Do step renames a method or moves a folder, update `plan.md` in the same pass so the review doesn't flag drift. (from 001)
- **Prove each database safeguard on its own**: when testing that foreign keys or unique indexes block a change, save and assert each case separately; one failing statement hides the others. (from 001)
- **"Update" methods should change only what the plan says**: take the specific fields (version, path) rather than a whole details record, so identity-like fields can't change by accident. (from 001)
- **Case-insensitive matching in SQL needs a Unicode-aware upper()**: SQLite's `upper()`/`lower()` only fold ASCII, so compare against .NET-normalized shadow columns or a registered function, and test with an accented value (`José Müller`). (from 002)
- **Sort keys must match across views**: when two places sort the same thing (the catalogue list and a search column), use the same keys, and test with values that sort differently as text and as numbers (9 against 10). (from 002)
- **Write the tests for a layer before its code, even when the shape seems obvious**: in 002 the Application and Api code came first and the tests after; the review then found untested orderings. Write the failing test file first. (from 002)
- **A field copied from other fields needs room for all of them**: when one value is built from others (a display name, a label, an audit entry's item name), size its limit from the sum of the sources' limits, and test with every source at its maximum. (from 003)
- **Check what happens to an auth cookie that outlives its data**: a cookie can name a user the database no longer has; validate the principal on each request so it becomes a 401, not a confusing error further in. (from 003)
- **Never unmount an open Fluent dialog**: keep it mounted and toggle `open`, and close it before navigating away (`afterDialogsClose`). Otherwise the next screen stays `aria-hidden`. Check it in a real browser too; jsdom only sometimes shows it. (from 004)
- **Every API-fed control needs the three states**: a drop-down or picker that silently shows nothing on error leads people into wrong actions (like adding a duplicate). Build the loading and error states into the shared control, and test both. (from 004)
- **A step that creates something before the main save must remember it**: if the main save fails, keep what was created in the form so a retry doesn't create it twice. (from 004)
- **Validate return addresses with the URL parser, not prefixes**: browsers drop tabs and newlines and read backslashes as slashes, so refuse those characters and check the origin. (from 004)
- **An aggregate whose rules span several rows needs one version for the whole**: EF Core saves only the changed columns, so two people editing different rows can both succeed and break a rule together. Give the root a concurrency token raised by any change inside it, and test with two contexts. (from 005)
- **Pass "before" to a rule that depends on it**: a rules check that runs after the aggregate has changed can't read the old value from it. A domain test missed this because it didn't change the aggregate first; the test over HTTP caught it. (from 005)
- **"Set or clear" inputs must be sent explicitly**: when null means clear, mark the property `[JsonRequired]`, or an empty body or a misspelt name silently clears the value. (from 005)
- **A flaky UI test can be the test environment, not timing**: trace it before adding waits. jsdom does no layout, so Fluent found no focusable field and hid every dialog after 250 ms; waiting longer could never help. `web/src/test/setup.ts` now supplies the layout Fluent asks for. (from 006)
- **Refresh both sides of a relationship**: VMs and applications show each other's names, so a change to either must refresh both. Put that in one helper instead of naming keys at each call. (from 006)
- **Don't let a dialog close while it is saving**: a late answer then lands in whatever is open next, even another record. The shared dialogs now block Cancel, Escape and backdrop clicks until the answer arrives, and ignore a second submit: Fluent's `disabledFocusable` doesn't stop a submit button. (from 006)
- **Look at the screenshot, not only the measurements**: a drop-down measured as visible while its portal painted over the whole page. Open every drop-down and picker in the browser walk-through, with a long list. (from 006)
- **When a list is cut short, count the rest by kind**: "and 1 more lost a placement" was wrong because the unnamed one had lost everything. Test a shortened message with more of each kind than it can name. (from 007)
- **Undo a migration in a test, with data in it**: `Down` passed on an empty table and failed on a foreign key once a row used the new column. (from 007)
- **The real app keeps answers for 30 seconds, the tests don't**: any answer that decides whether to ask or refuse (a usage count, whether a chosen team still exists) needs `staleTime: 0`, and a test that sets the real default. (from 007)
- **Check that a safeguard is on where the work happens**: the commit gate passed its own checks but never ran in project threads, which don't load plugins or Claude Code hooks from the repository. Try a gate by making it refuse something, in the place it is meant for. (from 009)
- **Prove a regression test by removing the fix**: a test written for a fix passed without it. Take the fix out once and watch the test fail. (from 009)
- **Give a page for one record a `key` from the start, and test a jump through the history with both records cached**: opening the second record for the first time shows the loading state, which closes the forms and hides the bug. (from 011)
- **Take out each part of a fix, not only the whole**: with two parts in place the tests passed, and removing them one at a time showed that one did nothing. Check timing in a real browser before deciding. (from 011)
- **When a list shows a value made from several fields, search it as shown**: the OS version was left out of search because plan 002 listed fields, not what people see on screen. (from 010)
