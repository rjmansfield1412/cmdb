# 001: Domain model and SQLite storage

## Goal

Model virtual machines, their software inventory (SBOM-style, including middleware such as IIS) and availability zones, and persist them in SQLite behind repository interfaces so another database can be added later without touching the domain.

Approved by Rob in the project chat on 2026-12-17 ("Let's do that and build step 2"), with availability zones added to the scope.

## Domain impact

New bounded context: **Inventory**. Two aggregates, referencing each other only by id.

- **AvailabilityZone** (aggregate root): a defined region that VMs live in. Has a unique `AvailabilityZoneName` (case-insensitive, 1 to 64 characters) and an optional description. Managed by users (add, rename, describe, delete).
- **VirtualMachine** (aggregate root): identified by a unique `MachineName` (case-insensitive, 1 to 63 characters: letters, digits, hyphen, underscore and dot; must start with a letter or digit). Mandatory reference to an AvailabilityZone by `AvailabilityZoneId` (decided by Rob in plan review: zones need to exist). Common details: environment, owner, description.
  - Owns a list of **SoftwareComponent** entities (its software inventory): name, vendor, `ComponentVersion`, `ComponentType` (OperatingSystem, Middleware, Runtime, Database, Application, Other) and optional install path.
  - Invariant: a VM cannot have two components with the same name and version (case-insensitive).
  - Invariant: a VM has at most one OperatingSystem component.
- Cross-aggregate rules handled outside the aggregates (in a domain service for the application layer to call):
  - Machine names are unique across all VMs.
  - Availability zone names are unique.
  - An availability zone that still has VMs cannot be deleted.

New glossary terms: **Availability zone**, **Inventory (bounded context)**.

## Acceptance criteria

1. A `MachineName` rejects empty, too long or invalid-character names, trims whitespace, and compares case-insensitively.
2. A VM can be registered with a machine name, a mandatory availability zone, environment, owner and description, and can be renamed, moved between zones and have its details updated.
3. Components can be installed, updated and uninstalled on a VM; duplicates (same name and version) and a second operating system are rejected with a domain exception.
4. An availability zone can be created, renamed and described; its name is validated like 1.
5. VMs and availability zones round-trip through the SQLite repositories, including the full software inventory.
6. The database rejects duplicate machine names and duplicate zone names regardless of case.
7. Uniqueness checks and "zone in use" checks are available through the repositories (`GetByNameAsync`, `CountInAvailabilityZoneAsync`) and the `InventoryUniquenessService` domain service.
8. The database provider is chosen in configuration (`Database:Provider`, `ConnectionStrings:Cmdb`); SQLite is the only provider for now, and adding another touches Infrastructure only.
9. The API applies migrations at startup and creates the SQLite file if it is missing.
10. The domain project still has no framework references (architecture tests stay green).

## Test plan

- **Domain** (`Cmdb.Domain.Tests`): value objects (`MachineName`, `AvailabilityZoneName`, `ComponentVersion`), `VirtualMachine` behaviour and invariants, `AvailabilityZone` behaviour, the uniqueness domain service with fake repositories.
- **Infrastructure** (new `Cmdb.Infrastructure.Tests`): repository round trips, unique-index behaviour, zone-in-use query, provider selection, against SQLite in-memory with migrations applied.
- **Api** (`Cmdb.Api.Tests`): app starts with a temp SQLite file and the database is created.

## Changes by layer

- **Domain**: `Common/` (Entity, AggregateRoot, DomainException, strongly typed ids), `Inventory/` (VirtualMachine, SoftwareComponent, ComponentType, MachineName, ComponentVersion, AvailabilityZone, AvailabilityZoneName, repositories, `InventoryUniquenessService`).
- **Application**: `IUnitOfWork` port.
- **Infrastructure**: `Persistence/CmdbDbContext`, fluent configurations, value converters, repositories, `UnitOfWork`, `DependencyInjection.AddCmdbPersistence`, SQLite migrations.
- **Api**: register persistence, apply migrations on startup, connection string in `appsettings.json`.
- **Tests**: new infrastructure test project; architecture test that Infrastructure is the only project referencing EF Core.

## Out of scope

- HTTP endpoints, fuzzy search and the web UI (step 3).
- Sign-in, RBAC and audit fields such as created-by (step 4; when login is disabled we will record the username typed at sign-in for audit, as assumed in the thread).

## Risks and open questions

- Every VM must be in an availability zone, so zones have to be created before VMs. Step 3's UI should make creating a zone easy from the VM form.
- EF Core migrations are per provider. SQLite migrations live under `Persistence/Sqlite/Migrations` with their own `SqliteCmdbDbContext`; another provider gets its own context subclass and folder.

## Plan changes

- Value objects compare case-insensitively, so EF Core was ignoring case-only renames. Added case-sensitive value comparers in Infrastructure and a test (found in review).
- Availability zone made mandatory on every VM, after Rob's plan review ("zones need to exist so make them mandatory"). The domain rejects a missing zone, the column is NOT NULL, and the database rejects unknown zones.

## Status

Done
