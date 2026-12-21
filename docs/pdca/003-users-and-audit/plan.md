# 003: Users, audit log and API additions for the UI (step 3, part 2 of 3)

## Goal

Give the web UI what it needs from the back end. People sign in with a username (the sign-in page is a shell until SSO exists). Every change records who made it in an audit log, and the log can be read back. VM search can show the installed versions of chosen products. Product names become unique on their own.

Source: the UI review with Rob on 2026-12-21 (`/mnt/project-files/cmdb/ui-grill-summary.md`). Rob agreed to split the rest of step 3 into two plans: this one (back end) and 004 (the screens). It builds on plan 002 (PR 3).

## Lessons applied

- **Write the tests for a layer before its code** (002): each layer's test file is written and seen failing before its implementation.
- **Case-insensitive matching needs a Unicode-aware upper()** (002): usernames and product names compare through .NET-normalized shadow columns, tested with accented values.
- **Prove each database safeguard on its own** (001): the unique indexes for usernames and product names each get their own test.
- **Keep plan text in step with the code** (001): renames during Do go under "Plan changes".

## Decisions this plan makes (please check these)

1. **How a request says who is acting: a sign-in cookie.** `POST /api/session` takes a username only. The API finds or creates the user, records a sign-in, and sets an HttpOnly, SameSite=Strict cookie (ASP.NET Core cookie authentication) holding the user id. Every later request carries that cookie, so the API knows who is acting without the UI sending anything extra. When SSO arrives (step 5), OpenID Connect issues the same cookie and nothing else changes.
   - Why not a header with the user id: it's no less spoofable while passwords aren't checked, it gives no real sign-out, and it would be thrown away at SSO time.
2. **The password never reaches the API.** The sign-in request has no password field, and the API rejects any request body that includes one (400), so a mistake in the UI shows up in tests rather than in a log. Nothing about passwords is logged or stored.
3. **Everything under `/api` needs a signed-in user**, apart from `/api/health` and the sign-in endpoints. Without the cookie, the API answers 401. This matches the UI, which opens on the sign-in page.
4. **Audit entries are written in the same save as the change**, so a change is never saved without its entry, and an entry is never saved without its change.
5. **Several versions per cell.** A VM can have several versions of one product installed, so each product column in search results holds a list of versions (often one, sometimes more, empty if not installed).

## Domain impact

Two new bounded contexts, each with one aggregate. Inventory and Catalog don't refer to them.

### Identity (`Cmdb.Domain.Identity`)

- **User** (aggregate root): `UserId`, `Username` (value object: 1 to 100 characters, trimmed, no control characters, unique ignoring case), `DisplayName` (1 to 200 characters; equals the username until SSO supplies one).
- Created on first sign-in. Renaming and SSO linking come later.

### Audit (`Cmdb.Domain.Audit`)

- **AuditEntry** (aggregate root, append-only, no update or delete methods): `AuditEntryId`, `At` (UTC), `UserId`, `Action`, `ItemType`, `ItemId`, `ItemName`, optional `VirtualMachineId`, and a short `Summary`.
  - `Action`: SignedIn, SignedOut, Created, Updated, Deleted.
  - `ItemType`: User, VirtualMachine, InstalledSoftware, AvailabilityZone, OsCatalogEntry, ProductCatalogEntry.
  - `ItemName` is copied at the time (e.g. the machine name), so the log still reads well after the item is deleted or renamed.
  - `VirtualMachineId` is set for VM and installed-software entries, so a VM's history includes its software changes.
  - `Summary` says what kind of change it was, without old or new values, e.g. "Renamed", "Moved to another zone", "Installed Redis 7.2.4", "Uninstalled Redis 7.2.4".

### Catalog change

- **Product names are unique on their own**, ignoring case, whatever the vendor (Rob, 2026-12-21). `ProductCatalogEntry.UniqueKey` becomes the name only. This replaces plan 001's vendor + name rule and its unique index.

New glossary terms: **User**, **Username**, **Signed-in user**, **Audit entry**, **Audit log**, **VM history**.

## API

| Route | What it does |
| --- | --- |
| `POST /api/session` `{ "username": "rob" }` | Signs in: finds or creates the user, records SignedIn, sets the cookie, returns the user. |
| `GET /api/session` | The signed-in user, or 401. |
| `DELETE /api/session` | Signs out: records SignedOut, clears the cookie. |
| `GET /api/audit` | The audit log, newest first. Filters: `user`, `action`, `itemType`, `from`, `to` (dates); `page`, `pageSize`. SignedIn and SignedOut entries are left out until there is an administrator role. |
| `GET /api/virtual-machines/{id}/history` | The VM's own entries and its installed-software entries, newest first, paged. |
| `GET /api/virtual-machines?...&versionsOf={productId}` | Search as before. Each `versionsOf` (repeatable, at most 10) adds that product's installed versions to every row: `"productVersions": { "<productId>": ["7.2.4", "7.0"] }`. |

Each audit entry in a response has: id, at, the user's id and display name, action, item type, item id, item name, VM id and summary.

## Acceptance criteria

1. Signing in with a new username creates the user (display name = username) and a SignedIn entry; signing in again with the same name in another case reuses the same user.
2. A sign-in request that includes a password property is rejected with 400, and no password is stored or logged.
3. Without the cookie, every `/api` route except health and sign-in returns 401. With it, the existing API works as before.
4. Signing out records SignedOut and clears the cookie; the next request is 401.
5. Every successful create, edit and delete of a VM, installed software, zone, OS entry or product writes exactly one audit entry with the signed-in user, the right action, item type, id, name and summary, in the same save as the change.
6. A change that fails (400, 404, 409) writes no audit entry.
7. After a VM is deleted, the audit log still shows its name, who deleted it and when.
8. `GET /api/audit` filters by user, action, item type and date range, pages, and leaves out sign-in and sign-out entries.
9. `GET /api/virtual-machines/{id}/history` returns the VM's entries and its software entries, newest first.
10. `versionsOf` adds each chosen product's installed versions to every search row, as a list (empty when not installed, several when several versions are installed). More than 10 is a 400.
11. Two products with the same name and different vendors are rejected (409), ignoring case, by both the rules service and the database index.
12. Usernames are unique ignoring case, including accented letters, by both the rules check and the database index.
13. Architecture tests pass: Identity and Audit have no framework references, and Inventory and Catalog don't depend on them.

## Test plan

Tests first, by layer.

- **Domain:** `Username` validation and case-insensitive equality (including accents); `User.Create`; `AuditEntry` creation and its required fields; product key is name only.
- **Application:** the sign-in service creates or reuses a user and records SignedIn; each use case records one audit entry with the right fields, and none when it throws (fakes for the current user and audit repository); `versionsOf` validation.
- **Infrastructure:** user and audit entry round trips; unique username index (case, accents); product name unique index; audit queries (each filter alone, combined, paging, sign-ins excluded); VM history includes software entries; search `productVersions` with zero, one and two versions; the product-key migration on existing rows.
- **API:** sign in, session, sign out; 401 without the cookie on a sample of routes; password property rejected; audit entries visible after each kind of change; failed change leaves no entry; deleted VM still in the log; history endpoint; `versionsOf` over HTTP. The existing 002 tests sign in first through the shared test client.
- **Architecture:** new contexts free of framework references; Inventory and Catalog don't reference Identity or Audit.

## Changes by layer

- **Domain:** `Identity/` (`User`, `UserId`, `Username`, `IUserRepository`); `Audit/` (`AuditEntry`, ids, `AuditAction`, `AuditItemType`, `IAuditLogRepository` with append only); `Catalog/ProductCatalogEntry.cs` (key is name only).
- **Application:** `ICurrentUser` port (who is acting); `Identity/SessionService` (sign in, sign out); `Audit/AuditRecorder` used by every use case before it saves; `Audit/IAuditLogQuery` port with `AuditLogService` for the two read endpoints; `Search` gains `versionsOf` in the query, criteria and row DTO.
- **Infrastructure:** mappings for `Users` and `AuditLog` tables (normalized username shadow column with a unique index; indexes on audit `At`, `UserId`, `VirtualMachineId`); repositories; `EfAuditLogQuery`; search projection for product versions; migration `UsersAuditAndProductNames`, which also recomputes product keys and fails clearly if two existing products share a name.
- **Api:** cookie authentication and a fallback authorization policy requiring a signed-in user; `SessionController`, `AuditController`, VM history action; `HttpCurrentUser` reading the user id claim; JSON option to reject unknown properties on the sign-in body; 401 as problem details.
- **Docs:** CLAUDE.md glossary, the API section, the product uniqueness rule and the roadmap (step 3 is now plans 002, 003 and 004).

## Out of scope

- The screens, including the sign-in page, VM list columns and audit pages (plan 004).
- Checking passwords, roles and administrator-only views (step 5).
- Old and new values in audit entries, and how long entries are kept.
- Sorting or filtering by a product version column.
- Named views saved on the server.
- Applications (step 4).

## Risks and open questions

- **The audit log is not proof of who acted** until passwords or SSO exist: anyone can sign in as any name. Trusted internal network only, as agreed.
- **Product name rule on existing data.** No real data exists yet. If a local database has two products with the same name, the migration stops with a message naming them; rename one and run it again.
- **CSRF.** The cookie is SameSite=Strict and the API only accepts JSON bodies, which together block cross-site form posts. Revisit when SSO arrives.
- **Depends on PR 3.** This plan's code goes on top of plan 002 and can only merge after PR 3.

## Plan changes

- (Do) If two existing products share a name, the migration stops with SQLite's own "UNIQUE constraint failed: ProductCatalog.NormalizedKey" error rather than a message naming them; SQL migrations can't raise a custom message on SQLite. The comment in the migration says what to do.
- (Do) SQLite can't compare or order `DateTimeOffset` columns, so the SQLite context stores them as sortable numbers (`DateTimeOffsetToBinaryConverter`). Other providers keep their native type.
- (Do) Use cases get the time from `TimeProvider` (tests use `FakeTimeProvider`).
- (Do) A `from` date after the `to` date is a 400. VM history for a VM that no longer exists is a 404; its entries stay in the audit log.
- (Do) The sign-in body is an Api record (`SignInRequest`) that rejects unknown JSON properties; Application's `SignInInput` stays free of serialization attributes.
- (Act) An audit item name holds up to 400 characters and a summary up to 500, so the longest OS display name (317) and software label (265) fit.
- (Act) A sign-in cookie for a user who no longer exists counts as signed out (401), and the cookie is Secure-only outside Development.

## Status

Approved by Rob on 2026-12-21. Done on 2026-12-21: reviewed twice, see `review.md`.
