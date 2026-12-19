# CMDB: guidance for Claude

A Configuration Management Database for an internal team of about 500 people. It records virtual machines and the software installed on each one (a software bill of materials), with search, CRUD and configurable views.

## Stack

- **Back end:** C# on .NET 10, ASP.NET Core Web API (`src/`), xUnit tests (`tests/`).
- **Front end:** React 19 + TypeScript, Vite, Vitest + Testing Library (`web/`).
- **Database:** SQLite first, via EF Core behind repository interfaces, so other providers (SQL Server, PostgreSQL) can be added in Infrastructure only.
- **Auth (later):** optional OpenID Connect SSO with role-based access, switchable at startup.

## How to work here: PDCA

Every change goes through the `pdca` plugin in `plugins/pdca`:

1. `/pdca:plan <change>` writes `docs/pdca/<id>/plan.md` and waits for approval.
2. `/pdca:do` implements it, tests first.
3. `/pdca:check` runs `node scripts/check.mjs` (the same check CI runs) until green.
4. `/pdca:act` has the `pdca:reviewer` agent review the diff, fixes findings, commits, and records lessons in `docs/pdca/LESSONS.md`.

`/pdca:cycle <change>` runs all four. A hook blocks `git commit` unless the working tree is exactly what last passed the check.

Commands:

- Full check: `node scripts/check.mjs`
- .NET only: `dotnet test Cmdb.slnx` (filter with `--filter "FullyQualifiedName~Name"`)
- Web only: `cd web && npm test` / `npm run lint` / `npm run build`
- New migration (SQLite): `dotnet tool restore && dotnet ef migrations add <Name> --project src/Cmdb.Infrastructure --context SqliteCmdbDbContext --output-dir Persistence/Sqlite/Migrations`
- Run locally: `dotnet run --project src/Cmdb.Api` (http://localhost:5080) and `cd web && npm run dev` (http://localhost:5173, proxies `/api`)

## Architecture rules (domain-driven design)

Dependencies point inwards. Architecture tests in `tests/` enforce the first two.

| Layer | Project | May depend on | Contains |
| --- | --- | --- | --- |
| Domain | `Cmdb.Domain` | nothing | Aggregates, entities, value objects, domain events, domain exceptions, repository interfaces for aggregate roots |
| Application | `Cmdb.Application` | Domain | Use cases (commands and queries), DTOs, ports such as search, validation |
| Infrastructure | `Cmdb.Infrastructure` | Application, Domain | EF Core `DbContext`, mappings, repository implementations, provider selection (`Database:Provider`), one `DbContext` subclass and migrations folder per provider |
| Api | `Cmdb.Api` | Application, Infrastructure (composition root only) | HTTP endpoints, auth, DI wiring |

Rules:

- The domain has **no** framework references (no EF Core, no ASP.NET). Map persistence in Infrastructure with fluent configuration, not attributes.
- Aggregates guard their invariants. State changes go through intention-revealing methods (`InstallComponent`, `Rename`), not public setters.
- Use value objects for concepts with rules (`MachineName`, `SemanticVersion`-like `ComponentVersion`). They are immutable and validated on creation.
- One repository per aggregate root. No generic repository exposing `IQueryable`.
- Controllers stay thin: translate HTTP to an application command or query and back.
- Database-provider-specific code lives only in Infrastructure. Tests that touch persistence use SQLite (in-memory or a temp file).
- Treat warnings as errors (set in `Directory.Build.props`). Don't suppress an analyzer without a comment saying why.

## Ubiquitous language

Two bounded contexts: **Catalog** (`Cmdb.Domain.Catalog`, reference data administrators maintain) and **Inventory** (`Cmdb.Domain.Inventory`, VMs and what runs on them). Inventory refers to catalogue entries and zones only by id.

| Term | Meaning |
| --- | --- |
| Configuration item (CI) | Anything the CMDB tracks. For now only virtual machines. |
| Virtual machine (VM) | Inventory aggregate root. Identified by its unique machine name. Requires an availability zone, an environment and an operating system. |
| Machine name | The VM's hostname, unique everywhere, compared case-insensitively. At most 63 characters. |
| Availability zone | A user-defined region that VMs run in. Aggregate root with a unique, case-insensitive name. Every VM must reference one; a zone with VMs cannot be deleted. |
| Environment | `DeploymentEnvironment`: Production, Staging, Test or Development. A fixed list. |
| OS catalogue entry | `OsCatalogEntry`: one OS release (family, vendor, name, edition, major and minor version, EOL date). Catalog aggregate root, unique by vendor + name + edition + versions, ignoring case. |
| OS family | Windows, Linux or Unix. |
| Build | A VM's own OS build or kernel version (`OperatingSystemBuild`), e.g. `20348.2849` or `5.14.0-427.el9`. |
| Product catalogue entry | `ProductCatalogEntry`: a non-OS software product (vendor, name, type). Catalog aggregate root, unique by vendor + name, ignoring case. |
| Product type | Middleware, Runtime, Database, Application or Other. |
| Installed software | A product catalogue entry installed on a VM at a free-text version, with an optional install path. Owned by the VM. The same product and version only once per VM. |
| Software inventory | A VM's OS plus all its installed software, like an SBOM. |
| In use | A zone, OS entry or product that any VM references. Things in use cannot be deleted. |

Cross-aggregate rules (unique names and keys, references that must exist, delete only when unused) live in `InventoryRulesService`, backed by unique indexes and foreign keys.

Add new terms here when a plan introduces them.

## Front end conventions

- Function components and hooks; TypeScript strict; no `any`.
- API calls live in `web/src/api/`, one module per resource, returning typed results.
- Every data view handles loading, empty and error states, and is keyboard accessible.
