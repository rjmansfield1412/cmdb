# 006: Reviews

## Round 1, 2026-12-22

VERDICT: REQUEST_CHANGES

FINDINGS
- [MAJOR] web/src/components/ComboBox.tsx:7-21 (used by pages/application/DependenciesSection.tsx:105-114, PlacementFields and ComponentFields in pages/application/ComponentsSection.tsx) — The new pickers' result list is almost invisible in a real browser. The list is absolutely positioned inside Fluent's DialogContent, which has `overflow-y: auto`. In "Add dependency" and "Add VM" the picker is the only field, so the content box stays 80 px high. I measured both dialogs in Chromium at 1280x800: the list spans 418-668 px but the content ends at 438 px, so 20 px of a 250 px list shows (half of the first option). The rest needs scrolling inside an 80 px strip. Nothing calls scrollIntoView on the active option either, so ArrowDown moves to options nobody can see. ProductPicker is the last field of the component dialog, so expect the same there (not measured). jsdom does no layout, so the tests can't catch this. Fix: render the list outside the clipping box (Fluent Portal/positioning, or Fluent's Combobox) or in normal flow, and scroll the active option into view. Re-check in a browser with 10 or more results.
- [MAJOR] web/src/pages/ZonesPage.tsx:37 — A cancelled "New zone" save can redirect the next edit to the wrong zone. `setEditing((current) => current && { ...current, zone: saved })` patches whichever dialog is open when the request returns. Reproduced: save new zone A with a domain, Cancel while the POST is pending, open "Edit B", then the POST returns and the domain is refused. The form now holds B's text with A's id, and Save sent `PUT /api/zones/{A}` with B's details. The window is short, but it writes to the wrong record. Without a refusal, onSuccess (line 43) closes B's dialog instead. Fix: ignore Cancel/Escape/backdrop while submitting (in FormDialog, which covers every use), or tag each opening of the dialog and only update the one that started the save. Add a test.
- [MINOR] web/src/pages/application/ComponentsSection.tsx:89-104 — Same cause. All four dialogs share one mutation whose onSuccess clears all of them, after waiting for every active query to refetch. Reproduced: save a component, Cancel while "Saving…", open "Add URL" and type; the late success closes that dialog and loses the typing. `change.reset()` doesn't stop the callback. The FormDialog fix above covers the form dialogs; ConfirmDelete needs the same.
- [MINOR] web/src/pages/vm/EnvironmentSection.tsx:27-35 — Pressing the section's Cancel while the impact is still being read doesn't stop the change. Reproduced with no applications on the VM: the form closes, then the PUT is sent anyway. With applications, the warning opens after the person cancelled. It needs a slow impact read when the cached one is over 30 s old. Fix: disable Cancel in EditableSection while saving, or pass an abort signal and check it after `mayAffectApplications()`.
- [MINOR] web/src/pages/vm/EnvironmentSection.tsx:67-69 — If the impact fails to load and Try again finds no applications, the dialog says "These applications stay on the VM and will be marked as needing review:" above an empty list (reproduced). Both delete dialogs guard on length; this one doesn't. Fix: when `placed` is empty, say no applications run on it.
- [MINOR] web/src/pages/VmPage.tsx:177-180, web/src/pages/ApplicationPage.tsx:164-167 — Opening the delete dialog doesn't re-read the impact; it shows what was cached when the page loaded. On a page left open, the warning can omit applications placed since. The plan accepts staleness only "while a warning is open", and CLAUDE.md now says to read the impact first. Fix: `void impact.refetch()` when opening, showing the loading state until it returns.
- [MINOR] web/src/components/SearchPicker.tsx:65-91 — The pickers use the full search (owner, OS, software, application names, URLs), sorted by name and capped at 20 plus the exclusions, but say "Start typing a name" and never say the list is cut. Typing "sql" in a large zone shows the first 20 VMs with SQL installed, and a VM named for it may be missing. Fix: when `totalCount` exceeds what is shown, say "Showing the first 20. Keep typing to narrow it."
- [MINOR] web/src/pages/ZonesPage.tsx:101-106 — When the zone saves but its domain is refused, the dialog is headed "Not saved", though the zone now exists and stays if the person cancels. Say the zone was saved and only the domain wasn't.
- [NIT] web/src/pages/ZonesPage.tsx:36 — The typed name is compared untrimmed with the trimmed saved one, so a trailing space makes a retry send a needless PUT and an extra "Edited" audit entry. Trim name and description first.

ACCEPTANCE CRITERIA: 1 to 18 and 20 MET (6 and 7 apart from the picker list finding). 19 NOT MET: picker options can't be seen or followed by keyboard, and the planned keyboard walk-through was mostly done with the mouse.

NOTES
Web types, routes and request bodies match the controllers and DTOs, including explicit nulls for the domain and the software link. No layering or security problems found. Tests run with staleTime 0 but the app uses 30 s, so they can't show stale-impact problems. No test for the new screens asserts a loading state.

### What was done

All nine findings are fixed. The picker list is in a portal, positioned under its box, and follows the arrow keys. Form dialogs, confirmations and page sections can't be cancelled while a save is on its way. The other fixes are as suggested. Each has a test that was seen failing on the reviewed code, except the picker's layout and the shared component dialogs: the first was checked in Chromium, the second follows from the dialog fix.

Moving the list to a portal showed another fault: the root element's full-height class was copied by Fluent to every portal, which then covered the page. The height is now an inline style.

## Round 2, 2026-12-22

VERDICT: APPROVE

FINDINGS
- [MINOR] web/src/components/FormDialog.tsx:43-46, web/src/components/EditableSection.tsx (submit), web/src/pages/NewApplicationPage.tsx:92. A second submit while saving is not blocked, so the "can't be closed while saving" fix has a gap. Fluent's `disabledFocusable` only drops the button's onClick. A `type="submit"` button still submits the form. Reproduced in Chromium: double-clicking Save, or pressing Enter twice, sends two POST /api/zones; a section's Save sends two PUTs. The late-answer problem from round 1 then comes back. The button pattern dates from 004, and I found no lasting wrong data, so this does not block.
- [MINOR] web/src/components/ComboBox.tsx:133 (with the new scrollIntoView at :52). Arrow keys get stuck when the mouse pointer rests on the list. Scrolling the active option into view moves another option under the still pointer, the browser fires mouseenter, and `setActive(index)` pulls the selection back. Reproduced: 12 ArrowDowns ended on the 8th option instead of the 16th.
- [NIT] web/src/components/Impact.tsx:62,76. When the browser is offline, TanStack Query pauses the read (`isFetching` false, status pending), so with no cached data the warning renders nothing. From reading the code, not reproduced.

All nine round 1 findings confirmed fixed, apart from the double-submit gap above. ACCEPTANCE CRITERIA: 1 to 20 MET.

### What was done

All three are fixed. Forms ignore a second submit while saving, including the new VM and sign-in pages. Hovering only tints an option. The warning keeps its loading state until there is an answer. The first two have tests that were seen failing before the fix.
