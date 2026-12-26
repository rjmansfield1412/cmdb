# 007: Teams as owners, and fixes from the domain model review

## Goal

Make "who owns this?" reliable by picking owners from a managed list of teams, and close the gaps the domain model review found before sign-in and roles (step 5) build on the model.

Source: the domain model review with Rob on 2026-12-23.

## Lessons applied

- **Value objects with custom equality** (001): `TeamName` gets a strict comparer and a "change only the case and reload" test.
- **Sort keys must match across views** (002): the Teams page and the Owner columns sort the same way.
- **A field copied from others needs room for all of them** (003): an audit summary holding an old and a new OS name needs more than today's 500 characters.
- **API-fed controls need loading, empty and error states** (004), and **"set or clear" inputs are sent explicitly** (005): clearing an owner sends `null`.

## Decisions

Decided by Rob on 2026-12-23:

- An owner is **a team from the team catalogue**. Owner is never free text: if the team doesn't exist, it must be created first.
- Editing a catalogue entry that is in use is **allowed after a warning**.

Made by this plan (please check these):

1. **An owner stays optional.** A VM or application can have no owner, as now. Rob has been asked whether every one must have an owner; if so, this changes, and test databases are recreated.
2. **Existing owner text is dropped, not converted.** Rob confirmed on 2026-12-23 that there will be no real data until single sign-on works. After the upgrade, test VMs and applications have no owner until someone picks a team; everything else about them is kept.
3. **A team in use can't be deleted**, like a zone. Renaming one shows everywhere at once.
4. **Teams have only a name and a description.** Who belongs to a team is left to step 5.
5. **A missing team can be added from the owner picker**, without leaving the form. The picker searches as you type and shows close matches first, to avoid duplicates such as "Payments" and "Payments team". When no team has exactly that name, it offers "Add team "Payments"", which creates the team and selects it. If the form's own save then fails, the new team stays selected, so trying again doesn't create it twice.
6. **Until step 5 adds roles, anyone signed in can manage teams**, as with zones.

## Domain impact

### A. The team catalogue (Catalog)

- **`Team`**: a new aggregate root in Catalog, beside OS entries and products, because it is reference data that VMs and applications refer to by id. `TeamName` is a value object of 1 to 200 characters (today's owner limit), unique ignoring case. Optional description.
- `VirtualMachine` and `BusinessApplication`: `Owner` (text) becomes `OwnerId` (`TeamId?`).
- `CatalogRulesService` keeps team names unique. `InventoryRulesService` checks that a chosen owner exists, and refuses to delete a team that owns anything.
- Copying an application to another zone keeps its owner.

### B. Editing catalogue entries that are in use (Catalog)

- Editing an OS entry or product stays allowed. The dialog first says how many VMs and applications use it, and asks for a yes when its name, edition or version changes.
- When the displayed name changes, the audit entry records both names: "Renamed from Red Hat Enterprise Linux 8 to Red Hat Enterprise Linux 9".

### C. Review reasons that say what was really lost (Inventory)

- Deleting a VM says when a component has nothing left in that VM's environment: "vm-web01 was deleted. Web has no VMs left in Production." Today it says only "lost a placement" if the component still runs in Test.
- Moving a VM to another environment says the same about the environment it left.
- The application can't see other VMs' environments, so the use case looks them up and passes them in.

### D. History that outlives the item (Audit)

- The history of a deleted VM or application can still be read. An id that never existed is still a 404.

### E. Names

- `ComponentVersion` becomes `SoftwareVersion`. No change to stored data.
- `CLAUDE.md` stops mentioning domain events and `InstallComponent`, which don't exist.
- `docs/adr/0001` records why VMs and applications share one context and are saved together, instead of reacting to events.

### Glossary changes

| Term | Meaning |
| --- | --- |
| Team | A group of people who own VMs and applications. Catalog aggregate root with a unique, case-insensitive name. |
| Owner | The team responsible for a VM or application. Optional. |

"In use" gains teams, "Review reason" and "VM history" are updated to match C and D.

## API impact

- `catalog/teams`: list, get, create, update (PUT), delete.
- VMs and applications: `owner` is read as `{ id, name }` or null, and written as `ownerId`. **This breaks callers that send `owner` as text**; the only known caller is our own web UI.
- VM and application search gain an `owner=` filter. Free-text search still finds owner names.
- `catalog/operating-systems/{id}/usage` and `catalog/products/{id}/usage`: how many VMs and applications use the entry.
- `virtual-machines/{id}/history` and `applications/{id}/history` work after deletion.

## Acceptance criteria

1. Teams can be listed, created, renamed, described and deleted. A name already taken, in any case, is a 409.
2. A team that owns a VM or application can't be deleted, and the message says what it owns.
3. A VM or application can be given a team, changed to another, or left without one. A team that doesn't exist is a 400, and so is owner text.
4. Renaming a team shows on every VM and application it owns.
5. A database from the previous version upgrades without errors. Its VMs and applications are kept, without an owner.
6. Both lists filter and sort by owner, and free-text search with typo tolerance still finds owners.
7. Copying an application keeps its owner.
8. Editing an entry in use says how many VMs and applications use it, and asks for a yes when the name, edition or version changes. If the count can't load, it says so and the edit is still allowed.
9. Changing a catalogue entry's displayed name records the old and new names, even at their maximum lengths.
10. Deleting a component's last VM in an environment says so in the review reason, even if it still runs in another environment.
11. Moving the last VM out of an environment says so too.
12. A deleted VM's or application's history can be read, and its address shows when it was deleted, by whom, and its history. An unknown id is still "not found".
13. Every team change is audited, and the audit log filters by team.
14. New screens have loading, empty and error states and work with the keyboard, in light and dark.
15. Typing a team that doesn't exist offers to add it, and adding it selects it. An existing name in any case selects that team instead. Adding a team that someone else has just added explains that and offers theirs. If the form's save fails, trying again doesn't create the team twice.
16. The full check passes.

## Test plan

Written before each layer's code. Numbers are acceptance criteria.

- **Domain:** `TeamTests` and `TeamNameTests` (1); `CatalogRulesServiceTests` (1); `InventoryRulesServiceTests` (2, 3); `VirtualMachineTests` and `BusinessApplicationTests` (3, 10, 11).
- **Application:** use-case tests for owners, copying, usage counts, audit summaries and review reasons (3, 7, 8, 9, 10, 11, 13).
- **Infrastructure:** team persistence with a case-only rename (1); foreign keys tested one at a time (2); search, filter and sort (4, 6); a migration test starting from the previous schema, with a VM and an application that have owner text (5).
- **API:** `TeamEndpointTests` (1, 2, 13); VM and application endpoint tests (3, 4, 12).
- **Web:** `TeamsPage.test.tsx` (1, 2, 14); `TeamPicker.test.tsx` (14, 15); VM and application pages, lists and forms (3, 6, 12); `OperatingSystemsPage` and `ProductsPage` (8); `AuditLogPage` (13).
- **By hand, during Check:** a browser walk-through with screenshots.

## Changes by layer

- **Domain:** `Team`, `TeamName`, `TeamId`, `ITeamRepository`; `VirtualMachine`, `BusinessApplication`, `CatalogRulesService`, `InventoryRulesService`; `SoftwareVersion`; `AuditItemType.Team`; a longer audit summary.
- **Application:** `Catalog/TeamCatalogService`; owner in the VM, application, copy and search code; usage queries; `AffectedApplications`; `AuditLogService`.
- **Infrastructure:** team mapping and repository, owner foreign keys, search, one migration.
- **Api:** `TeamsController`; usage endpoints; changed VM and application inputs.
- **web:** Teams page and menu entry, a team picker with "Add team" in the four owner forms, owner filters, edit warnings, a "deleted" view with history.
- **Docs:** `CLAUDE.md`, `README.md`, `docs/adr/0001`, `LESSONS.md`.

## Out of scope

- Team membership, and permissions that depend on ownership (step 5).
- Linking users to single sign-on by the provider's own id, and marking earlier audit entries as unverified (step 5).
- Merging two teams, and contact details for a team.
- Restoring deleted items, or a "decommissioned" state.
- Old and new values in the audit log beyond catalogue names.

## Risks and open questions

- **Size.** Teams touch every layer. If the pull request gets too big, B to E can go first in their own.
- **The upgrade deletes owner text.** That is safe only while there is no real data, so this must merge before real data is entered.

## Plan changes

Made while building, on 2026-12-23:

- The impact API's `otherPlacements` is now `othersInEnvironment`: a component's other VMs in the same environment, to match the new review reasons. The screens say "its only VM in Production".
- A failed "Add team" because someone else has just added it selects theirs and says so, rather than asking.
- Product editing asks for a yes when the name changes; products have no edition or version of their own.

## Status

Done. Approved by Rob and built on 2026-12-23.
