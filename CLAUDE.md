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

| Term | Meaning |
| --- | --- |
| Inventory | The bounded context for VMs, their software and availability zones (`Cmdb.Domain.Inventory`). |
| Configuration item (CI) | Anything the CMDB tracks. For now only virtual machines. |
| Virtual machine (VM) | Aggregate root. Identified by its unique machine name. |
| Machine name | The VM's unique name, compared case-insensitively. |
| Software component | Something installed on a VM: operating system, middleware (e.g. IIS, Tomcat), runtime, database engine, or application. Owned by the VM aggregate. |
| Component type | Category of a software component: OperatingSystem, Middleware, Runtime, Database, Application, Other. |
| Software inventory | The full list of software components on a VM, like an SBOM. A VM has at most one operating system and no duplicate name + version. |
| Availability zone | A user-defined region that VMs run in. Aggregate root with a unique, case-insensitive name. A VM optionally references one by id; a zone with VMs cannot be deleted. |

Add new terms here when a plan introduces them.

## Front end conventions

- Function components and hooks; TypeScript strict; no `any`.
- API calls live in `web/src/api/`, one module per resource, returning typed results.
- Every data view handles loading, empty and error states, and is keyboard accessible.
