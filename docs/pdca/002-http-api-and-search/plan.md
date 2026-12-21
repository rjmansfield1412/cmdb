# 002: HTTP API and search (step 3, part 1 of 2)

## Goal

Let people and the web UI manage everything step 2 modelled (availability zones, the OS and product catalogues, virtual machines and their installed software) over a JSON HTTP API. Add a search over virtual machines that matches free text and filters by zone, environment, OS, product and product type.

Step 3 is split into two PDCA cycles so each review stays small:

- **002 (this plan):** application use cases, HTTP endpoints, search, error handling.
- **003 (next plan):** the React screens on top of this API: VM list and search, VM detail and editing, zones and catalogue management, configurable views.

## Lessons applied

- **Keep plan text in step with the code** (001): any rename made during Do is recorded under "Plan changes" in the same pass.
- **"Update" methods change only what the plan says** (001): each update endpoint maps to one intention-revealing aggregate method and takes only its fields.
- **Prove each database safeguard on its own** (001): the API tests for 409 responses (duplicate, in use) assert each case in its own test.

## Domain impact

Mostly none: this plan exposes the step 2 model. Three small changes:

1. **New product type `ContainerPlatform`** (from the applications review with Rob on 2026-12-19), for products such as SUSE Rancher, so "which VMs run Kubernetes?" is a filter. Stored as the next enum value; no data exists, so no data migration is needed.
2. **Conflict errors get their own type.** `DomainException` stays for broken rules (bad input, 400). A new `DomainConflictException : DomainException` is thrown when a name or catalogue key is taken, or something in use is deleted (409). The rules service throws it; messages are unchanged.
3. **`CatalogRulesService`** in `Cmdb.Domain.Catalog` takes over catalogue uniqueness and "OS entry / product in use" checks from `InventoryRulesService` (follow-up from review 001). Inventory keeps machine and zone names and VM references.

New glossary term: **Container platform** (a product type for Kubernetes distributions such as Rancher).

## API

All routes are under `/api`. Bodies are JSON with camelCase names; enums travel as strings (`"Production"`, `"Linux"`, `"ContainerPlatform"`). Ids are GUIDs.

| Resource | Routes |
| --- | --- |
| Availability zones | `GET /zones`, `POST /zones`, `GET /zones/{id}`, `PUT /zones/{id}` (name, description), `DELETE /zones/{id}` |
| OS catalogue | `GET /catalog/operating-systems`, `POST`, `GET /{id}`, `PUT /{id}`, `DELETE /{id}` |
| Product catalogue | `GET /catalog/products` (optional `type` filter), `POST`, `GET /{id}`, `PUT /{id}`, `DELETE /{id}` |
| Virtual machines | `GET /virtual-machines` (search, below), `POST`, `GET /{id}` (full detail with installed software), `DELETE /{id}` |
| VM changes | `PUT /virtual-machines/{id}/name`, `/zone`, `/environment`, `/operating-system` (entry id and build), `/details` (owner, description) |
| Installed software | `POST /virtual-machines/{id}/software` (product, version, path), `PUT /virtual-machines/{id}/software/{softwareId}` (version, path), `DELETE /virtual-machines/{id}/software/{softwareId}` |

VM changes are separate small endpoints, one per aggregate method, rather than one big PUT. That keeps each change intention-revealing and lets step 5's audit record what changed. The 003 edit form can call the ones whose fields changed.

Catalogue and zone lists are small (tens to hundreds of rows), so they return everything, sorted for display: zones by name; OS entries by family, vendor, name, then major and minor version compared numerically where both are numbers; products by vendor then name. VM detail and list responses include display names for the zone, OS and products, so the UI needs no extra lookups.

### Errors

Every error is an RFC 9457 problem details response with a readable `detail`:

- **400** for invalid input or a broken rule (`DomainException`), including a zone, OS entry or product id that doesn't exist when a VM refers to it.
- **404** when the resource in the URL doesn't exist.
- **409** for a duplicate name or catalogue key, or deleting something in use (`DomainConflictException`). If two requests race and the database's unique index or foreign key rejects the save, Infrastructure translates that into the same 409, not a 500.

## Search

`GET /api/virtual-machines?q=&zone=&environment=&os=&product=&productType=&sort=&page=&pageSize=`

- **`q`** is free text. It is split on spaces, and every term must match (AND). A term matches if it appears anywhere, ignoring case, in the machine name, owner, description, OS vendor/name/edition, OS build, or the vendor, name or version of any installed product. So `redis prod-eu` finds VMs that run Redis and whose name contains "prod-eu".
- **Filters** narrow by ids or enum values: `zone`, `environment`, `os` (OS entry), `product` (installed at any version), `productType` (any installed product of that type, e.g. `ContainerPlatform`). Each filter can repeat to mean "any of".
- **Sort** by name (default), zone, environment, OS or owner, ascending or descending.
- **Paging**: `page` from 1, `pageSize` 1 to 200 (default 50). The response carries `items`, `totalCount`, `page` and `pageSize`.
- Each row has id, name, zone, environment, OS display name and build, owner and the number of installed products.

The search is a port, `IVirtualMachineSearch`, in Application, implemented in Infrastructure with provider-neutral EF Core LINQ. A provider-specific engine (SQL Server full text, PostgreSQL trigrams) can replace it later in Infrastructure only.

### Typo tolerance

Added at Rob's request when approving the plan (2026-12-21). A misspelt term such as `elastcsearch` still finds VMs running Elasticsearch.

- For each term, the search first checks whether it appears exactly (as a substring, ignoring case) in any searchable value. If it does, only exact matches count, so a correct term never pulls in look-alikes.
- If it doesn't, the term is compared with the words in the searchable values (split on spaces, `-`, `_`, `.`, `/` and similar) using Damerau-Levenshtein distance: terms of 1 to 3 characters must be exact, 4 to 7 characters allow 1 edit, 8 or more allow 2. Every word within that distance becomes an alternative, and the VM matches the term if it contains any alternative.
- The response lists each correction under `corrections` (for example `{"term": "elastcsearch", "matches": ["ELASTICSEARCH"]}`), so the UI can say "Showing results for elasticsearch".
- The matching rules live in Application as plain code (`FuzzyTermResolver`), tested on their own. The words come from a port (`ISearchVocabulary`) that Infrastructure fills from the database, so the logic is the same for every provider.

## Acceptance criteria

1. Zones, OS entries and products can each be listed, read, created, edited and deleted over HTTP, with the list order above.
2. A VM can be registered, read with its installed software and display names, renamed, moved zone, given another environment, switched OS entry or build, have owner and description changed, and deleted.
3. Software can be installed, updated (version and path only) and uninstalled on a VM over HTTP.
4. Invalid input returns 400, an unknown id in the URL returns 404, and a VM referring to a missing zone, OS entry or product returns 400. Each response is problem details with a readable message.
5. Duplicate machine names, zone names and catalogue entries (ignoring case) return 409. Deleting a zone, OS entry or product that a VM uses returns 409 and names the number of VMs.
6. A unique index or foreign key violation that slips past the rules checks (a race) returns 409, not 500.
7. Search matches every term of `q` against the fields listed, ignoring case, and combines with the filters, sort and paging as described. `productType=ContainerPlatform` finds the VMs that run a container platform.
13. A misspelt term within the allowed distance finds the same VMs as the correct spelling, and the response reports the correction. A term that matches exactly is never widened. A term with no exact or close match returns no results.
8. `ContainerPlatform` is a valid product type end to end (domain, storage, API).
9. Catalogue uniqueness lives in `CatalogRulesService`; behaviour is unchanged.
10. Controllers contain no business logic: each translates HTTP to one application command or query and back.
11. The architecture tests still pass: Application has no EF Core or ASP.NET references, Domain has no framework references.
12. The OpenAPI document is served in Development and lists every endpoint.

## Test plan

Tests are written first, by layer.

- **Domain:** `ContainerPlatform` parses and stores; `CatalogRulesService` uniqueness and in-use checks (moved tests); conflict checks throw `DomainConflictException`.
- **Application:** `FuzzyTermResolver`: exact terms are not widened, distance limits by term length, transpositions count as one edit, word splitting, no match gives no alternatives. (AC 13) Each use case against fakes: the happy path, 404 for a missing aggregate, rules called before saving, the unit of work saved once. (AC 2 to 5, 9)
- **Infrastructure:** search against in-memory SQLite with a seeded set of VMs: each field `q` matches, multiple terms, every filter on its own, combined filters, each sort, paging and total count, case-insensitivity. Constraint violation translated to a conflict, tested separately for a unique index and a foreign key. (AC 6, 7, 8)
- **API (integration, `WebApplicationFactory` with a temp SQLite file):** one test per route for the success status and body shape; 400, 404 and 409 problem responses, one test per cause; enums as strings; OpenAPI lists the routes. (AC 1 to 5, 12)
- **Architecture:** existing tests, plus "controllers depend only on Application". (AC 10, 11)

## Changes by layer

- **Domain:**
  - `Catalog/ProductType.cs`: add `ContainerPlatform = 6`.
  - `Common/DomainConflictException.cs`: new.
  - `Catalog/CatalogRulesService.cs`: new, moved from `InventoryRulesService`.
  - `Inventory/InventoryRulesService.cs`: keep machine and zone names, VM references and zone in use; throw `DomainConflictException` for conflicts.
  - Repository interfaces: add the "load many by id" lookups the read side needs, if the queries can't use the search port instead.
- **Application:**
  - `Zones/`, `Catalog/OperatingSystems/`, `Catalog/Products/`, `VirtualMachines/`: command and query records with one handler class each, plus DTOs. No mediator library; handlers are plain classes registered in DI.
  - `NotFoundException`.
  - `VirtualMachines/Search/IVirtualMachineSearch.cs`: the search port, criteria and result page types.
  - `DependencyInjection.cs`: `AddCmdbApplication()`.
- **Infrastructure:**
  - `Search/EfVirtualMachineSearch.cs`.
  - Unit of work: translate unique and foreign key violations to `DomainConflictException` (SQLite error codes detected in the SQLite provider class, so other providers add their own).
  - Migration for the product type only if the enum mapping needs one (it is stored as text or int; confirm during Do).
- **Api:**
  - Controllers: `ZonesController`, `OperatingSystemsController`, `ProductsController`, `VirtualMachinesController`, `InstalledSoftwareController`.
  - Exception-to-problem-details handler (`IExceptionHandler`) for the 400, 404 and 409 mapping.
  - JSON options: string enums, camelCase.
- **Docs:** CLAUDE.md glossary (Container platform) and an API section listing the routes; README "Run it locally" mentions the OpenAPI document.

## Out of scope

- The web UI, including configurable views (plan 003).
- Applications, components, placements and endpoints (step 4, from the applications review on 2026-12-19).
- Sign-in, roles and audit (now step 5).
- Optimistic concurrency: last write wins, as Rob decided on 2026-12-18.
- Bulk import and export.
- Seed catalogue data.

## Risks and open questions

- **Typo tolerance cost.** The vocabulary is read from the database on each search that has a term. At a few thousand VMs that is a few thousand short strings; if it gets slow, cache it in Infrastructure and refresh it on save.
- **Search performance on SQLite.** `LIKE '%term%'` can't use an index. That's fine at this scale (thousands of VMs); the port lets a bigger provider swap in a better engine.
- **Step 2 is not merged yet.** PR 1 was closed without merging. This work is built on top of the step 2 branch and can only merge after it.
- Earlier plans call sign-in "step 4". After the applications review it is step 5; this plan and CLAUDE.md use the new numbering.

## Plan changes

- (2026-12-21, approval) Typo tolerance added to the search, at Rob's request.
- (Do) Use cases are one application service per resource (`ZoneService`, `OsCatalogService`, `ProductCatalogService`, `VirtualMachineService`, `VirtualMachineSearchService`) with one method per command or query, rather than one class per command. Same thin controllers, far less boilerplate.
- (Do) `CatalogRulesService` takes only catalogue uniqueness. The "OS entry or product in use" checks stay in `InventoryRulesService`, because answering them needs VM repositories and Catalog must not depend on Inventory. AC 9 reads accordingly.
- (Do) Application services are registered in the Api composition root (`ApplicationServices.cs`), so Application needs no DI package.
- (Do) Application tests cover the fuzzy matching and the search service; the other use cases are covered end to end by the API tests against SQLite, which exercise the same paths without a second set of fakes.
- (Do) Widening the product type column for `ContainerPlatform` (17 characters) needs a migration, `ProductTypeLength`. It changes only the model snapshot on SQLite, which doesn't enforce text lengths.
- (Review) SQLite's `upper()` only folds ASCII letters, so `SqliteFunctions` replaces it on every connection with .NET's invariant upper-casing. A delete that races another delete is a 409. A page above 100,000 is a 400. `corrections[].term` is the word as typed. Enums must be strings, not numbers.
- (Do) Search query names: `sort` plus `descending=true`; filter names are singular and repeat (`zone=a&zone=b`). `q` accepts at most 10 words and each misspelt word expands to at most 20 look-alikes.

## Status

Done (approved by Rob on 2026-12-21 with typo tolerance; reviewer approved on the second review)
