# 001: Domain model and SQLite storage (revision 2)

## Goal

Model virtual machines, the operating system and software installed on each one, the availability zones they run in, and managed catalogues of operating systems and software products. Persist all of it in SQLite behind repository interfaces so another database can be added later without touching the domain.

Revision 2 reworks the first build after Rob's plan review on 2026-12-18 (decisions in `/mnt/project-files/cmdb/step2-grill-summary.md`). No data exists yet, so the initial migration is regenerated.

## Domain impact

Two bounded contexts:

- **Catalog**: reference data that administrators maintain in the UI.
- **Inventory**: virtual machines and what is installed on them. Inventory refers to catalogue entries and zones only by id.

### Catalog

- **OsCatalogEntry** (aggregate root): one operating system release that VMs can run.
  - `OsFamily`: Windows, Linux or Unix (fixed list).
  - `Vendor`: e.g. Microsoft, Red Hat. Required.
  - `Name`: e.g. Windows Server 2022, Red Hat Enterprise Linux. Required.
  - `Edition`: e.g. Datacenter, Server. Optional.
  - `MajorVersion`: e.g. 10, 9. Required. `MinorVersion`: e.g. 0, 4. Optional. Free text, up to 32 characters, because vendors number differently.
  - `EolDate`: end-of-life date. Optional.
  - Unique by vendor + name + edition + major + minor, ignoring case.
- **ProductCatalogEntry** (aggregate root): a software product other than an OS.
  - `Vendor` (optional, e.g. Microsoft), `Name` (required, e.g. IIS, Apache Tomcat), `ProductType`: Middleware, Runtime, Database, Application or Other (fixed list).
  - Unique by vendor + name, ignoring case.
- A catalogue entry that any VM uses cannot be deleted.

### Inventory

- **AvailabilityZone** (aggregate root): a region VMs run in, managed in the UI. Unique name, ignoring case. Optional description. A zone that has VMs cannot be deleted.
- **VirtualMachine** (aggregate root):
  - `MachineName`: a hostname that is unique everywhere, ignoring case. 1 to 63 characters: letters, digits, `-`, `_`, `.`, starting with a letter or digit.
  - `AvailabilityZoneId`: required.
  - `Environment`: Production, Staging, Test or Development (fixed list). Required.
  - `Owner` (free text until sign-in exists) and `Description`: optional.
  - `OperatingSystem`: required. It references an `OsCatalogEntryId` and stores this VM's own `Build` (build number or kernel, e.g. `20348.2849` or `5.14.0-427.el9`). The build is optional, so a VM can be recorded before anyone knows it.
  - **Installed software**: a list of entries, each with a `ProductCatalogEntryId`, a free-text `Version` (required) and an `InstallPath` (optional).
  - Invariant: the same product at the same version can only be installed once on a VM. Different versions side by side are allowed. (Suggested in the review and not yet confirmed. Approving this plan confirms it.)
- The OperatingSystem component type and the "one OS component" rule are removed. The OS is now a dedicated, required field.

### Cross-aggregate rules

A domain service checks these before saving. Unique indexes and foreign keys in the database back them up.

- Machine names are unique. Zone names are unique. Catalogue entries are unique (by the keys above).
- When a VM is registered or changed, the zone, OS entry and product entries it references must exist.
- A zone, OS entry or product entry can only be deleted when no VM uses it.

New glossary terms: **Catalog**, **OS catalogue entry**, **Product catalogue entry**, **Installed software**, **Environment**, **OS family**, **Build**.

## Acceptance criteria

1. `MachineName` rejects names that are empty, too long or contain invalid characters. It trims surrounding whitespace and compares ignoring case.
2. A VM can only be registered with a zone, an environment from the fixed list and an OS catalogue entry. It can be renamed, moved to another zone, switched to another OS entry or build, and have its environment, owner and description changed.
3. Software can be installed, updated (version and path) and uninstalled on a VM. Installing the same product at the same version twice is rejected. Two versions of one product are allowed.
4. OS catalogue entries can be created and edited. Family is validated, vendor, name and major version are required, the EOL date is optional, and duplicates are rejected ignoring case.
5. Product catalogue entries can be created and edited. Name and type are required, and duplicates by vendor and name are rejected ignoring case.
6. Availability zones can be created, renamed and described. Their names are unique ignoring case.
7. Everything round-trips through the SQLite repositories: VMs with their OS, build and installed software, zones, and both catalogues.
8. The database rejects duplicate machine names, zone names and catalogue entries regardless of case. It also rejects VMs that point to a zone, OS entry or product that does not exist.
9. Deleting a zone, OS entry or product entry that a VM uses is refused with a clear message by the domain service, and blocked by the database too.
10. The database provider is chosen in configuration (`Database:Provider`, `ConnectionStrings:Cmdb`). SQLite is the only provider for now, and adding another touches only Infrastructure.
11. The API applies migrations at startup and creates the SQLite file if it is missing.
12. Domain, Application and Api still do not reference EF Core, and the domain has no framework references (architecture tests).

## Test plan

- **Domain**: value objects; the `OsCatalogEntry`, `ProductCatalogEntry`, `AvailabilityZone` and `VirtualMachine` behaviour and invariants; the cross-aggregate domain service, tested with fake repositories.
- **Infrastructure**: repository round trips for all four aggregates; unique indexes (including case); foreign keys; "in use" queries; provider selection. All run against in-memory SQLite with migrations applied.
- **Api**: the app starts against a temporary SQLite file and the database is created.

## Changes by layer

- **Domain**:
  - New `Catalog/` folder: `OsCatalogEntry`, `OsFamily`, `ProductCatalogEntry`, `ProductType`, ids, and repository interfaces.
  - `Inventory/`:
    - Rework `VirtualMachine`: it gains `Environment` and `VmOperatingSystem`, and its components become `InstalledSoftware`.
    - Remove `ComponentType` and `SoftwareComponentDetails`.
    - Add the `Environment` enum.
  - Replace `InventoryUniquenessService` with `InventoryRulesService`, which covers uniqueness, references that must exist, and deletion when in use.
- **Infrastructure**: mappings and repositories for the new aggregates, unique indexes on normalized keys, and foreign keys with Restrict. Regenerate the `InitialInventory` migration as `Initial`.
- **Api**: no change beyond what step 2 already has.
- **Docs**: the CLAUDE.md glossary and architecture notes.

## Out of scope

- HTTP endpoints, fuzzy search and the web UI, including the screens for managing catalogues and zones (step 3).
- Sign-in, RBAC and audit (step 4).
- EOL dates for products other than operating systems (deferred).
- Optimistic concurrency: last write wins for now (Rob, 2026-12-18).
- Seed catalogue data. The catalogues start empty and are filled in through the UI. A starter set could be added in step 3 if wanted.

## Risks and open questions

- Product EOL dates and concurrency protection are deferred.
- Because the OS and zone are required and come from catalogues, an administrator must create at least one zone and one OS entry before anyone can add a VM. Step 3's VM form should let users add either one inline.
- Machine names are short hostnames (63 characters or fewer), not full DNS names.

## Plan changes

- (Revision 1) Value objects compare ignoring case, so EF Core missed renames that only changed the case. Added case-sensitive value comparers and a test (found in review). Still applies.
- (Revision 1, later) The availability zone was made required.
- (Revision 2) Catalogues for operating systems and products, the fixed environment list, and a required OS with a per-VM build, from Rob's plan review.
- (Revision 2, during Do) The environment enum is `DeploymentEnvironment`, to avoid clashing with `System.Environment`. The VM's OS is two plain properties (`OperatingSystemId`, `OperatingSystemBuild`) rather than a `VmOperatingSystem` value object, because EF Core can't put a foreign key inside a complex type and nothing else needed the wrapper.
- (Revision 2, review) `UpdateSoftware` changes only the version and install path; swapping products means uninstall then install. Names and other text reject control characters.

## Status

Done (revision 2 approved by Rob on 2026-12-19)
