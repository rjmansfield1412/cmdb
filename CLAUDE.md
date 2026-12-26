# CMDB: guidance for Claude

A Configuration Management Database for an internal team of about 500 people. It records virtual machines and the software installed on each one (a software bill of materials), with search, CRUD and configurable views.

## Stack

- **Back end:** C# on .NET 10, ASP.NET Core Web API (`src/`), xUnit tests (`tests/`).
- **Front end:** React 19 + TypeScript, Vite, Vitest + Testing Library (`web/`).
- **Database:** SQLite first, via EF Core behind repository interfaces, so other providers (SQL Server, PostgreSQL) can be added in Infrastructure only.
- **Auth:** OpenID Connect single sign-on with three roles, or a username only. The sign-in mode is set at startup (`SignIn` settings, see `README.md`).

## How to work here: PDCA

Every change goes through the `pdca-*` skills in `.claude/skills`:

1. `/pdca-plan <change>` writes `docs/pdca/<id>/plan.md` and waits for approval.
2. `/pdca-do` implements it, tests first.
3. `/pdca-check` runs `node scripts/check.mjs` (the same check CI runs) until green.
4. `/pdca-act` has the `pdca-reviewer` agent review the diff, and the `security-reviewer` agent too when the change could affect security, fixes findings, commits, and records lessons in `docs/pdca/LESSONS.md`.

`/pdca-cycle <change>` runs all four. A git hook (`.githooks/pre-commit`) refuses Claude's commits unless what is staged is exactly what last passed the check. If `git config core.hooksPath` doesn't print `.githooks`, run `git config core.hooksPath .githooks` first. Never use `--no-verify`. Git skips the hook for clean merges, cherry-picks and reverts, so run the check after those.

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
| Domain | `Cmdb.Domain` | nothing | Aggregates, entities, value objects, domain exceptions, repository interfaces for aggregate roots |
| Application | `Cmdb.Application` | Domain | Use cases (commands and queries), DTOs, ports such as search, validation |
| Infrastructure | `Cmdb.Infrastructure` | Application, Domain | EF Core `DbContext`, mappings, repository implementations, provider selection (`Database:Provider`), one `DbContext` subclass and migrations folder per provider |
| Api | `Cmdb.Api` | Application, Infrastructure (composition root only) | HTTP endpoints, auth, DI wiring |

Rules:

- The domain has **no** framework references (no EF Core, no ASP.NET). Map persistence in Infrastructure with fluent configuration, not attributes.
- Aggregates guard their invariants. State changes go through intention-revealing methods (`InstallSoftware`, `Rename`), not public setters.
- Use value objects for concepts with rules (`MachineName`, `SoftwareVersion`). They are immutable and validated on creation.
- VMs and the applications they affect are saved in one transaction, not through events (`docs/adr/0001`).
- One repository per aggregate root. No generic repository exposing `IQueryable`.
- Controllers stay thin: translate HTTP to an application command or query and back.
- Every endpoint that changes something carries `[RequireRole(...)]`, and is listed with its role in `tests/Cmdb.Api.Tests/SignIn/RoleTests.cs`. Without it, anyone signed in could call it.
- Database-provider-specific code lives only in Infrastructure. Tests that touch persistence use SQLite (in-memory or a temp file).
- Treat warnings as errors (set in `Directory.Build.props`). Don't suppress an analyzer without a comment saying why.

## Ubiquitous language

Four bounded contexts: **Catalog** (`Cmdb.Domain.Catalog`, reference data administrators maintain), **Inventory** (`Cmdb.Domain.Inventory`, VMs, the applications on them and the zones they are in), **Identity** (`Cmdb.Domain.Identity`, the people who sign in) and **Audit** (`Cmdb.Domain.Audit`, who changed what). VMs and applications refer to catalogue entries, teams, zones and each other only by id. Inventory and Catalog know nothing of Identity or Audit (an architecture test checks this); Audit refers to users by id.

| Term | Meaning |
| --- | --- |
| Configuration item (CI) | Anything the CMDB tracks: virtual machines and applications. |
| Virtual machine (VM) | Inventory aggregate root. Identified by its unique machine name. Requires an availability zone, an environment and an operating system. Its zone never changes; its environment rarely does. |
| Machine name | The VM's hostname, unique everywhere, compared case-insensitively. At most 63 characters. |
| Availability zone | A user-defined region that VMs run in. Aggregate root with a unique, case-insensitive name. Every VM and application must reference one. Each zone is deployed independently. |
| External domain | `ExternalDomain`: a zone's own public host name, such as `eu.example.com`. Optional, unique across zones. When set, External URLs of the zone's applications must be on it or below it; one recorded before the domain was set may keep its URL. |
| Environment | `DeploymentEnvironment`: Production, Staging, Test or Development. A fixed list. |
| OS catalogue entry | `OsCatalogEntry`: one OS release (family, vendor, name, edition, major and minor version, EOL date). Catalog aggregate root, unique by vendor + name + edition + versions, ignoring case. |
| OS family | Windows, Linux or Unix. |
| Build | A VM's own OS build or kernel version (`OperatingSystemBuild`), e.g. `20348.2849` or `5.14.0-427.el9`. |
| Product catalogue entry | `ProductCatalogEntry`: a non-OS software product (vendor, name, type). Catalog aggregate root, unique by name alone, ignoring case, whatever the vendor. |
| Product type | Middleware, Runtime, Database, Application, ContainerPlatform or Other. |
| Container platform | Product type for Kubernetes distributions such as SUSE Rancher, so "which VMs run Kubernetes?" is a filter. |
| Team | `Team`: a group of people who own VMs and applications. Catalog aggregate root with a unique, case-insensitive name (`TeamName`) and an optional description. Who belongs to it isn't recorded yet. |
| Owner | The team responsible for a VM or application. Optional, and never free text: a missing team is added to the catalogue first. |
| Usage | How many VMs and applications refer to a catalogue entry, shown before it is edited. |
| Installed software | A product catalogue entry installed on a VM at a free-text version (`SoftwareVersion`), with an optional install path. Owned by the VM. The same product and version only once per VM. |
| Software inventory | A VM's OS plus all its installed software, like an SBOM. |
| Application | `BusinessApplication`: Inventory aggregate root (the class name avoids the `Cmdb.Application` namespace). Belongs to one zone for good, and its name is unique there. The same application in three zones is three records sharing only a name. |
| Component | A named part of an application, with a component type and an optional product. Owned by the application. |
| Component type | Web, Api, Worker, Database, Cache, Search or Other. |
| Placement | A component running on a VM in the application's zone, optionally linked to the software installed there. At most one per component and VM. |
| Endpoint | A URL that reaches a component in one environment, with an exposure and an optional site name (IIS site or Tomcat context). The VMs behind it are the component's placements in that environment. `EndpointUrl` ignores host case, default ports, a trailing slash and the case of percent-escapes; path case matters. |
| Exposure | External (URL unique across the whole CMDB) or Internal (URL unique within the zone). |
| Dependency | One application needing another in the same zone. Cycles are allowed. |
| Review reason | What changed under an application (a VM deleted or moved to another environment, software uninstalled, a dependency deleted), when and who. It says so when a component has no VMs left in the environment. |
| Needs review | An application with at least one review reason. Marking as reviewed clears only the reasons the person was shown. |
| Impact | What is affected if a VM or application fails, directly or through dependencies, with the shortest route to each. |
| In use | A zone, OS entry, product or team that a VM or application references. Things in use cannot be deleted. |
| User | Identity aggregate root: someone who signs in. Created on first sign-in. Has a `Username`, unique (ignoring case) only among username-only users, and a `DisplayName`. A single sign-on user also has an external identity, and takes both names from the provider at each sign-in. A username-only user and a single sign-on user are never joined, even if the names match. |
| Signed-in user | Who is acting in a request, with their role and whether they are verified, from the sign-in cookie (`ICurrentUser`). |
| Role | `Role`: what a signed-in person may do. Reader (see everything), Editor (also change VMs and applications, and add products and teams) or Administrator (also maintain zones and the catalogue, and see sign-ins). Belongs to the sign-in, not to the user. |
| Role groups | `RoleGroups`: which of the provider's groups give which role. The highest wins, and no match gives Reader. |
| Sign-in mode | `SignInMode`: SingleSignOn, ReadOnlyFallback (single sign-on is down: a username is enough, everyone is a Reader) or UsernameOnly (everyone is an Administrator). Set at startup, with no default outside development. A sign-in made in one mode is refused in the others. |
| External identity | `ExternalIdentity`: the identity provider's permanent ID for a person (issuer and subject), compared exactly. The only way a single sign-on user is recognised. |
| Verified | Said of a sign-in, and the audit entries made during it, when the identity provider confirmed who the person is. |
| Audit entry | Audit aggregate root, append-only: when, which user, action (SignedIn, SignedOut, Created, Updated, Deleted), item type, item id, item name at the time, the VM it belongs to, whether the user was verified, and a short summary. No old or new values yet. |
| Audit log | All audit entries, newest first. Every change writes one entry in the same save as the change (`AuditRecorder`), plus one for each application it leaves needing review. Only Administrators see sign-ins and sign-outs. |
| VM history | A VM's own audit entries plus its installed software's. Like an application's history, it can still be read after the item is deleted. |
| View | A VM or application list's search, filters, sort, columns and page, kept in the page address so it can be bookmarked or shared. The VM list's column choice is also remembered in the browser. |

Cross-aggregate rules are domain services backed by unique indexes and foreign keys: `CatalogRulesService` keeps catalogue entries and teams unique; `InventoryRulesService` keeps machine and zone names unique, checks that a VM's references exist, and refuses to delete anything in use; `ApplicationRulesService` keeps application names and URLs unique, and checks that placements and dependencies stay in the zone. An application's `Version` row token is raised by any change inside the aggregate, so simultaneous edits conflict (409). Conflicts (taken names, things in use) throw `DomainConflictException`; other broken rules throw `DomainException`.

Add new terms here when a plan introduces them.

## HTTP API

Routes live under `/api` (OpenAPI at `/openapi/v1.json` in Development). JSON is camelCase with enums as strings. Errors are problem details: 400 for broken rules and bad input, 401 when not signed in, 403 when the role is too low, 404 for an unknown id in the URL, 409 for conflicts.

- `session`: current user with `role` and `isVerified` (GET), sign out of the CMDB only (DELETE), and sign in with only a username (POST `{ "username" }`; any other property, such as a password, is a 400; 404 in single sign-on mode). Signing in sets the HttpOnly, SameSite=Strict `cmdb.session` cookie, which lasts `SignIn:Duration` and is refused in another sign-in mode. Everything else except `/api/health` and the two below needs the cookie.
- `session/options`: the sign-in mode, for the sign-in page.
- `session/sso?returnTo=`: goes to the identity provider, which comes back to `session/sso/callback`. A failure ends at `/sign-in?error=unavailable|refused|failed&returnTo=`.
- `audit`: the audit log (`?user=&action=&itemType=&from=&to=&page=&pageSize=`). Entries carry `isVerified`.
- `users`: everyone who has signed in, sorted by display name, with `isVerified` (for the audit log's person filter).
- `zones`, `catalog/operating-systems`, `catalog/products` (filter `?type=`): list, get, create, update (PUT), delete. `zones/{id}/external-domain` (PUT) sets or clears the external domain.
- `catalog/teams`: list, get, create, update (PUT), delete.
- `catalog/operating-systems/{id}/usage` and `catalog/products/{id}/usage`: how many VMs and applications use it. The API edits an entry in use without asking, so screens read this first to warn people.
- VMs and applications give `owner` as `{ id, name }` or null, and take `ownerId`.
- `virtual-machines`: search (`?q=&zone=&environment=&owner=&os=&product=&productType=&sort=&descending=&page=&pageSize=`), get, register, delete, and one PUT per change: `/name`, `/environment`, `/operating-system`, `/details`.
- `virtual-machines/{id}/software`: install (POST), update version and path (PUT `/{softwareId}`), uninstall (DELETE `/{softwareId}`).
- `virtual-machines/{id}/history`: the VM history, also after the VM is deleted. `applications/{id}/history` is the same.
- `virtual-machines/{id}/impact` and `applications/{id}/impact`: what is affected. The API makes a change without asking, so screens read this first to warn people.
- `applications`: search (`?q=&zone=&environment=&owner=&needsReview=&sort=&descending=&page=&pageSize=`), get, create, delete, PUT `/name` and `/details`, `/history`, `/review` (POST the reason ids), `/copies` (POST a zone; returns what was left out), `/dependencies`.
- `applications/{id}/components`, and below each component `/placements` and `/endpoints`: add, change (PUT), remove.
- Search with `versionsOf={productId}` (repeat, at most 10) adds `productVersions` to each row: every installed version of each chosen product, as a list.

Search matches every word as a case-insensitive substring of the VM's name, owner, description, OS (vendor, name, edition and version, such as `9.4`) and build, its installed products and versions, and its applications' names and URLs (a URL finds only the VMs in that endpoint's environment). Application search covers name, owner, description, components, products and URLs. A word with no exact match falls back to close spellings (`FuzzyTermResolver`), reported in `corrections`.

## Roadmap

Step 3 is plans 002 (API and search), 003 (users, audit log and API additions for the UI) and 004 (web UI). Step 4 adds applications: plan 005 is the back end, 006 the screens. Plan 007 makes owners teams and fixes gaps in the model. Step 5 is plan 008, single sign-on and roles: first the back end, then the screens. Plan 012, the Windows install, comes after it. Password checks come later.

Tools to add later (Rob deferred these on 26 December 2026):

- A browser walk-through skill in `.claude/skills/`, which runs the app and takes screenshots of each screen in light and dark.
- The Microsoft Learn plugin, for current .NET and EF Core documentation. It is added to the owner's Claude account, not here.

## Front end conventions

- Function components and hooks; TypeScript strict; no `any`.
- API calls live in `web/src/api/`, one module per resource, returning typed results.
- Every data view handles loading, empty and error states (`DataState`), and is keyboard accessible.
- UI: Fluent UI (`@fluentui/react-components`), `react-router` for pages and view state in the address, TanStack Query for server data. Shared reference-data queries live in `web/src/app/queries.ts`; anything about VMs sits under the `vms` query key so one invalidation refreshes lists, pages, counts and history, and applications sit under `applications`. VMs and applications show each other, so after a change call `refreshInventory`, not one key.
- Use `AppLink` for links inside the app, so they look like Fluent links and keep router behaviour.
- Keep dialogs mounted and toggle `open`. Unmounting an open Fluent dialog can leave the rest of the page `aria-hidden`. To leave the page from inside a dialog, close it first and navigate with `afterDialogsClose`. The browser's Back and Forward can still remove an open one; `FocusManager` in `Providers` covers that, so keep it.
- A page for one record starts afresh for each id (`key={id}`), so an open form can't be saved to another record.
- Shared building blocks are in `web/src/components/`: `Section` and `EditableSection` for page sections, `ComboBox` and the pickers on it (`ProductPicker`, `TeamPicker`, `VmPicker`, `ApplicationPicker`), `Impact` for affected applications, `ConfirmDelete` for anything that needs a yes, `UsageWarning` when editing a catalogue entry, `DeletedItem` for the address of something that is gone.
- Warn before a change that affects applications: read the impact first, show it with `ImpactWarning`, and still allow the change if the list can't load.
- Anything that hangs out of a dialog (a list, a menu) goes in a Fluent `Portal`; dialog content clips it. Never put a layout class on `FluentProvider`: Fluent copies it to every portal.
- Drop-downs fed by the API use `QuerySelect` (loading and error states built in). Return addresses go through `safeReturnTo`.
- Pages after the first screen are lazy-loaded (`web/src/app/AppRoutes.tsx`).
- Tests render the whole app at an address (`renderApp`) against a fake API (`fakeApi`), and find things by role and accessible name.
