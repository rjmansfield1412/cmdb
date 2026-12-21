# 005: Applications, components, placements and endpoints (step 4, part 1 of 2)

## Goal

Record the applications the company runs, such as Customer Portal: what they are made of, which VMs each part runs on, which URLs reach them, and which other applications they depend on. Then the CMDB can answer "this URL is down, what's behind it?" and "if this VM fails, what's affected?".

This plan is the back end: domain, storage, API and search. Plan 006 adds the screens.

Source: the two applications reviews with Rob on 2026-12-19 and 2026-12-21 (`applications-grill-summary.md` and `step4-grill-summary.md` in the project's shared `cmdb/` folder).

## Lessons applied

- **Write the tests for a layer before its code** (002).
- **Value objects with custom equality need a strict `ValueComparer`** (001): application names and URLs, each with a "change only the case and reload" test.
- **Prove each database safeguard on its own** (001): every new unique index and foreign key gets its own test.
- **"Update" methods change only what the plan says** (001): one endpoint and one aggregate method per kind of change.
- **Case-insensitive matching needs a Unicode-aware upper()** (002): search over application text is tested with accented values.
- **A field built from others needs room for all of them** (003): review reasons and audit summaries are tested with every name at its maximum length.

## How zones and applications fit together

Each zone is deployed independently, so an application that runs in several zones is one record per zone, all with the same name (Rob, 2026-12-21). For example (domains made up):

| Application | Zone | External URL | Runs on |
| --- | --- | --- | --- |
| DTA | EU | `https://dta.eu.example.com` | VMs in EU |
| DTA | US West | `https://dta.uswest.example.com` | VMs in US West |
| DTA | US East | `https://dta.useast.example.com` | VMs in US East |

The three records share nothing but the name. Each has its own components, placements, URLs and dependencies, and searching for "DTA" lists all three with their zones. A customer with tenants in two zones uses two separate URLs. Tenants themselves aren't recorded yet.

## Decisions this plan makes (please check these)

These weren't covered in the reviews.

1. **Each application record stays in the zone it was created in**, like a VM. This doesn't limit where the application runs: DTA can have a record in every zone, and "Copy to another zone" creates the next one.
2. **Endpoint URLs are `http` or `https` only.** A URL containing a user name, password, query string or fragment is refused (400), so credentials can't be stored by accident.
3. **A URL is used once within a zone, whether it's External or Internal.** An External URL is also unique across the whole CMDB.
4. **A component is placed on a given VM at most once.**
5. **If a component names a product, a placement's linked software must be an install of that product** (400 otherwise). Neither the product nor the link is required.
6. **A zone with applications, or a product a component uses, counts as in use** and can't be deleted, as with VMs today.
7. **"Copy to another zone" leaves out an internal URL already used in the target zone**, and lists it with the unmatched dependencies.
8. **"Mark as reviewed" clears only the reasons the person was shown**, so one that arrives while they are reading isn't lost.
9. **A zone can record its external domain**, such as `eu.example.com`, because each zone has its own. It's optional and unique across zones. When a zone has one, its applications' External URLs must be on that domain or below it (400 otherwise), which catches a US East URL pasted into EU. Setting or changing the domain doesn't touch URLs already recorded.

## Domain impact

All in **Inventory**. The class is `BusinessApplication`, because `Application` clashes with the `Cmdb.Application` namespace. People, routes and the glossary say "application".

### BusinessApplication (new aggregate root)

- `ApplicationName` (value object: 1 to 100 characters, trimmed, unique within the zone ignoring case), a required and fixed zone, and an optional owner and description with the same limits as a VM's.
- **Components**: name (1 to 100 characters, unique within the application ignoring case), `ComponentType` (Web, Api, Worker, Database, Cache, Search, Other), and an optional product id.
- **Placements** of a component: a VM id, and an optional installed-software id on that VM.
- **Endpoints** of a component: `EndpointUrl`, `Exposure` (External, Internal), a required `DeploymentEnvironment`, and an optional site name (IIS site or Tomcat context, up to 200 characters).
- **Dependencies**: ids of other applications. Never itself, and each one once. Cycles are allowed.
- **Review reasons**: when, who (the display name as text, because Inventory knows nothing of Identity) and what happened. An application needs review while it has any.
- Removing a component removes its placements and endpoints.

`EndpointUrl` compares scheme, host, port and path. Scheme and host ignore case, default ports (80, 443) are dropped, the path is case-sensitive, and a trailing slash is ignored.

### VirtualMachine (changed)

- The zone is set at registration and can't change: `MoveToAvailabilityZone` is removed.

### AvailabilityZone (changed)

- Gains an optional `ExternalDomain` (value object: a host name, compared ignoring case, unique across zones).

### Rules across aggregates

`ApplicationRulesService` (new) checks:

- application names are unique within the zone, and URLs follow decisions 3 and 9;
- a placement's VM exists and is in the application's zone, and its software is installed on that VM (and matches decision 5);
- a dependency exists and is in the same zone.

`InventoryRulesService` gains the "in use" checks from decision 6.

These changes also update the affected applications, in the same save:

| Change | Effect on each affected application |
| --- | --- |
| VM deleted | Its placements on that VM are removed; needs review |
| VM's environment changed to a different one | Placements kept; needs review |
| Installed software uninstalled | The placement keeps the VM and loses the software link; needs review |
| Application deleted | Dependencies on it are removed; needs review |

Changing the version or path of installed software keeps the link and flags nothing.

New glossary terms: **Application**, **Component**, **Component type**, **Placement**, **Endpoint**, **Exposure**, **Dependency**, **Needs review**, **Review reason**, **Impact**, **External domain**. **In use** and **VM** are updated.

## API

All under `/api/applications` unless shown.

| Route | What it does |
| --- | --- |
| `GET /` | Search: `?q=&zone=&environment=&needsReview=&sort=&descending=&page=&pageSize=`. Sorts by name, zone or owner. The environment filter matches an application with a placement or endpoint in it. |
| `POST /`, `GET /{id}`, `DELETE /{id}` | Create, read and delete. The read includes components, placements with VM name and environment, endpoints with the VMs behind each, dependencies both ways, and review reasons. |
| `PUT /{id}/name`, `PUT /{id}/details` | Rename; change owner and description. |
| `POST /{id}/components`, `PUT` and `DELETE /{id}/components/{componentId}` | Components: name, type, product. |
| `POST .../{componentId}/placements`, `PUT` and `DELETE .../placements/{placementId}` | Place on a VM; change the software link; remove. |
| `POST .../{componentId}/endpoints`, `PUT` and `DELETE .../endpoints/{endpointId}` | Endpoints. |
| `POST /{id}/dependencies`, `DELETE /{id}/dependencies/{applicationId}` | Dependencies. |
| `POST /{id}/review` `{ "reasonIds": [...] }` | Mark as reviewed. |
| `POST /{id}/copies` `{ "zoneId": "..." }` | Copy to another zone. Returns the new application, plus the dependencies and URLs left out. 409 if the zone already has that name. |
| `GET /{id}/impact` | Applications affected if this one fails, with the route to each. |
| `GET /{id}/history` | The application's audit entries, paged. |
| `GET /api/virtual-machines/{id}/impact` | The VM's environment, the applications and components placed on it, and everything affected indirectly, with routes. Plan 006 uses it for the warnings before a delete or an environment change. |
| `GET /api/virtual-machines` | Matches application names and URLs too. Each row gains `applications` (id and name). |
| `PUT /api/zones/{id}/external-domain` `{ "externalDomain": "eu.example.com" }` | Sets or clears (null) the zone's external domain. It's separate from renaming, so a rename can't clear it. Zone reads include it. |
| `PUT /api/virtual-machines/{id}/zone` | **Removed.** |

- **URL searches respect the environment.** In the VM search, a URL finds only VMs behind that endpoint, not every VM its component runs on. An application name finds all of its VMs.
- **Impact** shows the shortest route to each application, lists each one once, and copes with cycles.

## Audit

- New item type `Application`. Changes to components, placements, endpoints and dependencies are recorded against their application, for example "Placed Database on vm-db01".
- A VM or application change that affects other applications writes its own entry plus one for each affected application. Everything else writes one entry, as now.

## Acceptance criteria

1. An application can be created, read, renamed, edited and deleted. A name already taken in the zone, in any case, is a 409; the same name in another zone is accepted.
2. Components can be added, edited and removed. Two with the same name in one application are rejected.
3. A component can be placed only on a VM in the application's zone, once per VM, optionally on software installed on that VM (decision 5 applies).
4. Endpoints follow decisions 2 and 3. `https://api.internal/orders` and `https://api.internal/billing` can both exist in one zone. The same internal URL can exist in two zones, and the same external URL can't. Host case, a default port or a trailing slash doesn't make a URL different, but path case does.
5. Reading an application lists, for each endpoint, only the component's VMs in that endpoint's environment.
6. Dependencies are refused across zones, on itself and when repeated. Cycles are accepted.
7. Each row of the "effect" table happens in the same save as the change that caused it, with a reason naming what happened, when and who. If the save fails, nothing changes.
8. Setting a VM's environment to the one it already has, or changing a software version or path, flags nothing.
9. Marking as reviewed clears only the reason ids sent, and is audited.
10. Copying does what the review decided, and lists every dependency and URL it left out.
11. VM and application impact include indirect dependants with a correct shortest route, and finish when dependencies form a cycle.
12. Application search matches name, owner, description, component names, products and URLs, tolerates typos, filters, sorts and pages.
13. VM search finds VMs by application name, and by URL only in the endpoint's environment. Rows list their applications.
14. A VM's zone can't be changed through the API, and the VM page shows it without an Edit button.
15. Zones with applications and products used by components can't be deleted (409).
16. Every change is audited as described above, and a failed change writes nothing.
17. Each unique index and foreign key refuses bad data on its own, and existing databases upgrade without losing data.
18. Architecture tests still pass: Domain has no framework references, and Inventory doesn't depend on Identity or Audit.
19. A zone's external domain can be set, changed and cleared, and two zones can't share one (409). With a domain set, an External URL on another domain is refused, including look-alikes such as `noteu.example.com`; Internal URLs aren't checked.
20. DTA can exist in EU, US West and US East at once, each with its own URLs and placements, and a search for "DTA" returns all three with their zones.

## Test plan

Tests first, by layer. Numbers are acceptance criteria.

- **Domain:** `ApplicationName`; `EndpointUrl` parsing, equality and refusals (4); aggregate rules for components, placements, endpoints and dependencies (2, 3, 6); review reasons added and cleared (7, 9); `ApplicationRulesService` (1, 3, 4, 6, 19); `ExternalDomain` (19); new "in use" checks (15).
- **Application:** the effect table, including the two "flags nothing" cases (7, 8); copy (10); impact with chains, two routes to one application, and a cycle (11); audit entries for each use case, none on failure (16); longest names fit in reasons and summaries.
- **Infrastructure:** round trips, including case-only changes; each index and foreign key alone (17); application search, with accents (12) and one name in three zones (20); VM search by application name and by URL per environment (13); the migration on a database with existing VMs (17).
- **API:** each route over HTTP, with its 400, 401, 404 and 409 cases (1 to 6, 9 to 13, 15, 19, 20); a VM delete end to end, from placements to review reasons and history (5, 7, 16); the zone route is gone (14).
- **Web:** the VM page shows the zone without an Edit button (14).
- **Architecture:** existing tests cover the new code (18).

## Changes by layer

- **Domain** (`Inventory/`): `BusinessApplication`, `ApplicationComponent`, `Placement`, `Endpoint`, `ReviewReason`, `ApplicationName`, `EndpointUrl`, `ComponentType`, `Exposure`, new ids, `IApplicationRepository`, `ApplicationRulesService`. Edit `AvailabilityZone` (`ExternalDomain`), `VirtualMachine`, `InventoryRulesService` and `Audit/AuditEntry.cs` (item type).
- **Application:** `Applications/` (`ApplicationService`, `ApplicationCopyService`, `ApplicationImpactService`, models); `Search/` (application search service and port, and `applications` on VM rows). `VirtualMachineService` updates affected applications and loses the zone move. `AuditLogService` gains application history.
- **Infrastructure:** configurations for `Applications`, `ApplicationComponents`, `Placements`, `Endpoints`, `ApplicationDependencies` and `ReviewReasons`; the repository; `EfApplicationSearch`; additions to `EfVirtualMachineSearch` and `EfSearchVocabulary`; migration `Applications`.
  - Two unique indexes back up the URL rules: zone + URL, and a nullable external-URL column. This avoids provider-specific filtered indexes.
  - Foreign keys to VMs, software, products, zones and applications restrict deletes, so a race becomes a 409.
- **Api:** `ApplicationsController`, `ApplicationComponentsController`, impact on `VirtualMachinesController`, removal of the zone route, service registration.
- **web:** remove zone editing from `VmPage.tsx` and `moveVirtualMachine` from `api/virtualMachines.ts`, and update their tests. Nothing else until 006.
- **Docs:** CLAUDE.md glossary, API section, rules and roadmap.

## Changes made while building

- The code that flags affected applications is a small class of its own, `AffectedApplications`, shared by `VirtualMachineService` and `ApplicationService`.
- `types.ts` in the web app gains the `Application` audit item type, so the audit log shows and filters the new entries. `EditableSection.tsx` gains `ReadOnlySection` for the VM's zone.
- A URL typed into a search is tidied the same way as a stored one (host case, default port, trailing slash), so a pasted URL finds its endpoint.

- After review: each application row has a version, raised by any change inside the application, so of two people changing one application at the same moment the second gets a 409 and reloads. An External URL recorded before its zone had a domain can keep its URL while its other details change. Percent-escapes in URLs are stored in upper case, so `%2f` and `%2F` count as one URL.

## Out of scope

- The screens and their warnings (plan 006), including the external domain on the Zones page.
- Versions of in-house applications.
- Kubernetes clusters as hosts, and tenants.
- One search box across VMs and applications, and a dependency diagram.
- Roles: anyone signed in can edit applications and mark them as reviewed (step 5).

## Risks and open questions

- **Warnings are the screen's job.** The API carries out a VM delete or environment change without asking; the screen reads `/impact` first. Until 006 is merged, the web UI gives no warning, but applications can only be created through the API until then.
- **Size.** This is the largest back-end plan so far. If the pull request gets too big to review comfortably, copy and impact can move to a pull request of their own.
- **Case-sensitive paths.** SQLite compares text case-sensitively. SQL Server usually doesn't, so that provider will need a case-sensitive collation on the URL columns when it's added.
- **Existing data.** The migration only adds tables and one empty zone column, so existing VMs and zones keep their data.

## Status

Approved by Rob on 2026-12-21, with zone domains (decision 9). Done: reviewed twice, second verdict APPROVE (`review.md`).
