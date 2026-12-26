# 007: Reviews

## Round 1, 2026-12-23

VERDICT: REQUEST_CHANGES

FINDINGS
- [MAJOR] src/Cmdb.Domain/Inventory/BusinessApplication.cs:167-169: a deleted VM's review reason understates the loss when more than three components have nothing left. The overflow text is always "N more component(s) lost a placement", even when the unnamed ones are also in `gone`. The comment on line 156 ("The worst news first, so it is never among those left unnamed") is therefore only true for three or fewer. Scenario: Api, Cache, Database and Web all run only on vm-1 (Production), and vm-1 is deleted. The reason reads "Api has no VMs left… Cache… Database… 1 more component lost a placement." Web is also gone from Production, but the text says the milder thing. That is what criterion 10 exists to prevent, and small applications on one VM are common. `NoteEnvironmentChange` gets this right ("and 1 more have no VMs left in …"). Fix: count the unnamed `gone` components separately from the unnamed "lost a placement" ones and word each group correctly. Add a domain test with four or more components that all lose their last VM; the existing test (`Components_with_nothing_left_are_named_before_the_others`) has only one such component. By code reading; not run.
- [MINOR] src/Cmdb.Infrastructure/Persistence/Sqlite/Migrations/20261223100329_TeamsAsOwners.cs:78-131: `Down` fails as soon as anything has an owner. EF moves `DROP TABLE "Teams"` ahead of the table rebuilds, while foreign keys are still on. Proven: I generated the Up and Down scripts and ran them on SQLite with foreign keys on. With every `OwnerId` null it succeeds; with one application owned by a team it stops with "FOREIGN KEY constraint failed". The upgrade itself is fine. Fix: start `Down` with SQL that sets `OwnerId` to NULL in both tables, or state that the migration can't be rolled back.
- [MINOR] web/src/components/TeamPicker.tsx:55 and web/src/lib/owner.ts:11-13: a form holding a team that has since been deleted leads to a dead end. Scenario: a new-VM draft has "Payments" selected, so `value.id` is set and kept in sessionStorage. Someone deletes that team, and Save returns 400 "Team <guid> is not in the team catalogue. Add the team first." The picker shows no error, and offers no "Add team" because `value.id` is set. Nothing refreshes the `teams` query after the 400, so retyping the name matches the cached deleted team and sends the same dead id, until the list happens to refetch. Fix: once the team list has loaded, treat an id that isn't in it as undefined (validation message plus "Add team"), and invalidate `teamsKey` when a save that sent an owner fails.
- [NIT] web/src/lib/owner.ts:4-7: the comment says names are compared "as the API compares them", but the API uses `ToUpperInvariant` and this uses the browser's locale through `toLocaleLowerCase()`. In a Turkish-locale browser, "it ops" doesn't match "IT Ops": the picker offers to add it, gets a 409, then can't find the existing team. Use `toUpperCase()`.
- [NIT] web/src/components/DeletedItem.tsx:29-31: if the history page is already cached from before the deletion (for example, delete a VM and then press Back), it says "This virtual machine no longer exists", without who or when, until the refetch lands. Keep the loading state while `history.isFetching` and no deletion entry has been found.
- [NIT] src/Cmdb.Domain/Inventory/ReviewReason.cs:41: the doc example still says "Database lost its only placement.", wording this change removed.

ACCEPTANCE CRITERIA: 1 to 9 and 11 to 16 MET (14's light and dark, and 16, per check.md). 10 NOT MET when more than three components lose their last VM; met for up to three.

NOTES
The "other VMs in this environment" lookup looks safe against stale reads: every affected application gets a review reason, which raises its Version, so simultaneous deletes or moves should conflict (409). Team delete/assign races are backed by the foreign keys and become 409. JsonRequired and refusing unknown properties on ownerId work as intended; layering and domain purity are fine. Nothing out of scope found. The plan's Status and LESSONS.md still need their Act updates.

### What was done

All six findings are fixed. The four that change behaviour beyond a browser's locale each have a test that was seen failing on the reviewed code. For the history page, waiting while the query is fetching would have looped, because showing the history starts another fetch; it waits for the first fetch after opening instead.

## Round 2, 2026-12-23

VERDICT: APPROVE

FINDINGS
- [NIT] web/src/pages/ApplicationPage.test.tsx:68 and :81: the sample review reason still says "Database lost its only placement.", which the API no longer produces. Use "Database has no VMs left in Production."

All round 1 findings were re-checked and are fixed. The migration was also undone and reapplied in a scratch copy with a VM and an application both owned by a team, and kept the VM and its placement.

ACCEPTANCE CRITERIA: 10 is now MET.

### What was done

The sample wording is updated.
