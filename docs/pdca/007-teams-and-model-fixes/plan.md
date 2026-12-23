# 007: Teams as owners, and fixes from the domain model review

## Goal

Make "who owns this?" reliable by picking owners from a managed list of teams, and close the gaps the domain model review found before sign-in and roles (step 5) build on the model.

Source: the domain model review with Rob on 2026-12-23.

## Lessons applied

- **Value objects with custom equality** (001): `TeamName` gets a strict comparer and a "change only the case and reload" test.
- **Case-insensitive matching needs a Unicode-aware upper()** (002): the migration groups existing owners with the registered .NET function, not SQLite's own `upper()`.
- **Sort keys must match across views** (002): the Teams page and the Owner columns sort the same way.
- **A field copied from others needs room for all of them** (003): an audit summary holding an old and a new OS name needs more than today's 500 characters.
- **API-fed controls need loading, empty and error states** (004), and **"set or clear" inputs are sent explicitly** (005): clearing an owner sends `null`.

## Decisions

Decided by Rob: an owner is **a team from a managed list**.

Waiting for Rob's answer: **what happens when someone edits a catalogue entry that is in use**. This plan assumes the recommended option, to allow it after a warning. Part B changes if he picks another.

Made by this plan (please check these):

1. **An owner stays optional.** A VM or application can have no owner, as now.
2. **Existing owner text becomes teams automatically.** Each different owner, ignoring case, becomes a team, and its items point to it. "Payments" and "Payments team" become two teams, to be tidied up by hand.
3. **A team in use can't be deleted**, like a zone. Renaming one shows everywhere at once.
4. **Teams have only a name and a description.** Who belongs to a team is left to step 5.
5. **Until step 5 adds roles, anyone signed in can manage teams**, as with zones.

## Domain impact

### A. Teams (Inventory)

- **`Team`**: a new aggregate root in Inventory, beside `AvailabilityZone`. `TeamName` is a value object of 1 to 200 characters (today's owner limit), unique ignoring case. Optional description.
- `VirtualMachine` and `BusinessApplication`: `Owner` (text) becomes `OwnerId` (`TeamId?`).
- `InventoryRulesService`: team names are unique, a chosen owner must exist, and a team that owns anything can't be deleted.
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
| Team | A group of people who own VMs and applications. Inventory aggregate root with a unique, case-insensitive name. |
| Owner | The team responsible for a VM or application. Optional. |

"In use" gains teams, "Review reason" and "VM history" are updated to match C and D.

## API impact

- `teams`: list, get, create, update (PUT), delete.
- VMs and applications: `owner` is read as `{ id, name }` or null, and written as `ownerId`. **This breaks callers that send `owner` as text**; the only known caller is our own web UI.
- VM and application search gain an `owner=` filter. Free-text search still finds owner names.
- `catalog/operating-systems/{id}/usage` and `catalog/products/{id}/usage`: how many VMs and applications use the entry.
- `virtual-machines/{id}/history` and `applications/{id}/history` work after deletion.

## Acceptance criteria

1. Teams can be listed, created, renamed, described and deleted. A name already taken, in any case, is a 409.
2. A team that owns a VM or application can't be deleted, and the message says what it owns.
3. A VM or application can be given a team, changed to another, or left without one. A team that doesn't exist is a 400.
4. Renaming a team shows on every VM and application it owns.
5. After the migration, every item that had an owner points to a team of that name. Owners differing only by case, accented letters included, share a team.
6. Both lists filter and sort by owner, and free-text search with typo tolerance still finds owners.
7. Copying an application keeps its owner.
8. Editing an entry in use says how many VMs and applications use it, and asks for a yes when the name, edition or version changes. If the count can't load, it says so and the edit is still allowed.
9. Changing a catalogue entry's displayed name records the old and new names, even at their maximum lengths.
10. Deleting a component's last VM in an environment says so in the review reason, even if it still runs in another environment.
11. Moving the last VM out of an environment says so too.
12. A deleted VM's or application's history can be read, and its address shows when it was deleted, by whom, and its history. An unknown id is still "not found".
13. Every team change is audited, and the audit log filters by team.
14. New screens have loading, empty and error states and work with the keyboard, in light and dark.
15. The full check passes.

## Test plan

Written before each layer's code. Numbers are acceptance criteria.

- **Domain:** `TeamTests` and `TeamNameTests` (1); `InventoryRulesServiceTests` (1, 2, 3); `VirtualMachineTests` and `BusinessApplicationTests` (3, 10, 11).
- **Application:** use-case tests for owners, copying, usage counts, audit summaries and review reasons (3, 7, 8, 9, 10, 11, 13).
- **Infrastructure:** team persistence with a case-only rename (1); foreign keys tested one at a time (2); search, filter and sort (4, 6); a migration test starting from the previous schema, with `José` and `JOSÉ` as owners (5).
- **API:** `TeamEndpointTests` (1, 2, 13); VM and application endpoint tests (3, 4, 12).
- **Web:** `TeamsPage.test.tsx` (1, 2, 14); VM and application pages, lists and forms (3, 6, 12); `OperatingSystemsPage` and `ProductsPage` (8); `AuditLogPage` (13).
- **By hand, during Check:** a browser walk-through with screenshots.

## Changes by layer

- **Domain:** `Team`, `TeamName`, `TeamId`, `ITeamRepository`; `VirtualMachine`, `BusinessApplication`, `InventoryRulesService`; `SoftwareVersion`; `AuditItemType.Team`; a longer audit summary.
- **Application:** `Teams/TeamService`; owner in the VM, application, copy and search code; usage queries; `AffectedApplications`; `AuditLogService`.
- **Infrastructure:** team mapping and repository, owner foreign keys, search, one migration.
- **Api:** `TeamsController`; usage endpoints; changed VM and application inputs.
- **web:** Teams page and menu entry, a team picker in the four owner forms, owner filters, edit warnings, a "deleted" view with history.
- **Docs:** `CLAUDE.md`, `README.md`, `docs/adr/0001`, `LESSONS.md`.

## Out of scope

- Team membership, and permissions that depend on ownership (step 5).
- Linking users to single sign-on by the provider's own id, and marking earlier audit entries as unverified (step 5).
- Merging two teams, and contact details for a team.
- Restoring deleted items, or a "decommissioned" state.
- Old and new values in the audit log beyond catalogue names.

## Risks and open questions

- **Size.** Teams touch every layer. If the pull request gets too big, B to E can go first in their own.
- **The migration can't be undone cleanly.** Going back would turn teams into text again and lose descriptions.
- **One decision is open** (part B, above).

## Status

Planned. Waiting for Rob's approval.
