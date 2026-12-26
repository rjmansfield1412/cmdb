# Review

`pdca-reviewer`, 26 December 2026. Plans 010 and 011 were reviewed together.

```
VERDICT: APPROVE

FINDINGS
- [MINOR] web/src/pages/VmPage.tsx:143 (same pattern at web/src/pages/ApplicationPage.tsx:119 and :131) — If someone confirms Delete on VM A and presses Forward to B before the server answers, `remove`'s `onSuccess` still runs after A's page has unmounted. It then calls `navigate('/virtual-machines', { replace: true })`, which takes the user off B and replaces B's history entry. The right VM is deleted and nothing is written to B, so criterion 2 holds. The bug predates this change and the plan doesn't cover it. I found it by reading the code and did not reproduce it. Suggested fix, here or as a follow-up: navigate only if the page is still mounted, but always do the cache removal and refresh. Copying an application needs the same guard.
- [NIT] web/src/lib/afterDialogsClose.ts:3 — The comment says leaving with a dialog open "leaves the next page hidden". With `FocusManager` in place that is no longer true. Point it to `FocusManager`, as the new `CLAUDE.md` text does.

ACCEPTANCE CRITERIA

Plan 010
1. Every word of the OS display name, version included, finds the VMs — MET (evidence: `SearchEndpointTests.Os_version_finds_the_vms_running_it`, for "enterprise linux 9.4" and "9.4", with no corrections; `SearchTests.An_os_version_matches_as_it_is_shown`; `Vocabulary_holds_every_searchable_value`)
2. Version matches as shown: joined by a dot, or major alone — MET (evidence: `SearchTests.An_os_version_may_lack_a_minor_part_or_contain_letters`, where "41" matches and "41." does not; same rule as `OsCatalogEntry.DisplayName`)
3. Case-insensitive substring — MET (evidence: "9." in `An_os_version_matches_as_it_is_shown`; "R2.SP1" finds the stored "r2"/"sp1". Bare "9" has no test of its own but uses the same `Contains`.)
4. Mistyped version of four or more characters falls back and says so — MET (evidence: `SearchEndpointTests.Mistyped_os_version_finds_the_vms_and_reports_the_correction`, "9.44" to "9.4")

Plan 011
1. Moving from A to B closes an open section form, and B starts from its own values — MET (evidence: `VmPage.test.tsx` "closes an open form, so its values cannot be saved to the other VM"; `key={id}` at VmPage.tsx:124)
2. The same move closes any open dialog, and nothing typed for A is sent to B — MET (evidence: `VmPage.test.tsx` "closes the %s dialog and leaves the page readable", for Add software and Delete VM. The edit and uninstall software dialogs aren't tested separately but sit under the same key.)
3. The new page is not left hidden from screen readers, on both the VM and application pages — MET (evidence: the same VM tests; `ApplicationPage.test.tsx` "closes the dialog and leaves the other application readable" and "leaves a different page readable too"; `VmListPage.test.tsx` column picker test)

NOTES
- I ran only the "history" tests in the VmPage and ApplicationPage files: 10 passed. I did not repeat the removed-fix runs or the Chromium checks; those rest on check.md.
- The Fluent and Tabster source supports the stated cause: Tabster is disposed when its last user unmounts, so one permanent `useFocusFinders()` caller keeps it alive. It is a public Fluent export.
- The version expression is plain LINQ inside Infrastructure, with no provider-specific code, and layering is unchanged.
- The move from per-page fixes to `FocusManager`, and the wider effect on other pages, are recorded under "Plan changes" in plan 011. Rob approved the earlier version, so mention this to him in the summary.
- Both plans still say "In progress"; update the status in the Act step.
```

## Response

- NIT: fixed.

## Follow-ups

- MINOR: deleting a VM or application, or copying an application, still moves the person to another page if they have already left through the history while the answer was on its way. No data is at risk, and it was there before this change.
