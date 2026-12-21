# 004: Web UI (step 3, part 3 of 3)

## Goal

Give people a web UI for the CMDB: sign in, find virtual machines with search, filters and a choice of columns, open a VM's own page to edit it section by section and manage its software, maintain zones, operating systems and products, and read the audit log.

Source: the UI review with Rob on 2026-12-21 (`/mnt/project-files/cmdb/ui-grill-summary.md`). It builds on plan 002 (PR 3) and plan 003 (the users and audit API).

## Lessons applied

- **Write the tests for a layer before its code** (002): each screen's test file is written and seen failing before the screen.
- **Sort keys must match across views** (002): the zone, OS and product pickers sort the way the API's lists do, and version cells sort as versions (9 before 10).
- **Keep plan text in step with the code** (001): changes during Do go under "Plan changes".

## Decisions this plan makes (please check these)

1. **Libraries.** Fluent UI (`@fluentui/react-components` 9.75 and `@fluentui/react-icons`), as agreed. `react-router` 8 for pages and for keeping search, filters, sort, columns and page in the address. `@tanstack/react-query` 5 for loading, caching and refreshing data, so every view gets loading, empty and error states the same way. All three support React 19.
2. **One small API addition: `GET /api/users`** (id, username, display name, sorted by display name), so the audit log's person filter can offer a list. Without it, the filter could only be set by clicking a name in a row. It reads users only and records nothing.
3. **"In use" messages count the VMs from the search API.** When a delete is refused with 409 because a zone, OS or product is in use, the UI runs a search filtered by that item (`zone=`, `os=` or `product=`, page size 1) to get the count, and links to the VM list with that filter. No API change.
4. **The new-VM form keeps a draft in the browser tab** (session storage). If someone leaves to add a missing zone or OS release and comes back, what they typed is still there. The draft is cleared on save or cancel.
5. **The product picker searches as you type.** It fetches the product list once and ranks names that start with the typed text first, then names that contain it, then close spellings (the same edit limits as the API's search). "Add product …" at the bottom creates it on the spot with the typed name.
6. **Product version columns: at most 10**, because the API accepts at most 10 `versionsOf`. Versions in a cell are sorted as versions ("7.2" before "7.10"), which closes the follow-up from 003's review. Version columns can't be sorted or filtered yet, as agreed.
7. **Search corrections are shown above the results**: "No exact match for *elastcsearch*. Showing *elasticsearch*." A near-miss hostname shows a different host, so this has to be prominent (from 002's review).
8. **Signing out, or any 401, goes to the sign-in page** and then back to the page the person was on.
9. **No browser end-to-end tests in CI yet.** Screens are tested with Vitest and Testing Library against a fake API. During Check I'll also run the real app (API and web) in a headless browser, walk the main paths and take screenshots for you to see.

## Screens

- **Sign in.** Username and password boxes, and a short note that passwords are not checked yet. The password is never sent, stored or logged. Signing in opens the VM list (or the page the person came from).
- **Shell.** Left-hand menu: Virtual machines, Zones, Operating systems, Products, Audit log. Top bar with the signed-in person's display name and Sign out. Compact rows. Light or dark following the computer's setting. Desktop first; the menu collapses on a tablet.
- **Virtual machines (first screen).** A prominent search box; filters for zone, environment, OS, product and product type; sortable columns; paging; a column picker with every VM column plus any catalogue product (its installed versions). Default columns: name, environment, zone, OS, owner. The column choice is remembered in the browser and, with everything else, kept in the address so a view can be bookmarked or shared. Each row links to the VM's page. "New VM" opens the form.
- **New VM.** One form: machine name, zone, environment, OS release, build, owner, description. Links to the Zones and Operating systems pages for missing entries; the draft survives the trip. Saving opens the new VM's page, where software is added.
- **VM page** (`/virtual-machines/:id`). Sections, each with its own Edit and Save: name; zone; environment; operating system and build; owner and description. A Software section: installed products with version and path, Add (product picker), edit version and path, Uninstall with a simple confirmation. A History section (newest first). Delete asks for the machine name to be typed. Back returns to the same search results.
- **Zones, Operating systems, Products.** A list with create, edit and delete in a dialog. Products can be filtered by type. Delete asks for a simple confirmation; if the item is in use, the message gives the number of VMs and links to them.
- **Audit log.** Newest first, with filters for person, action, item type and dates, and paging. Item names link to the item when it still exists.

## Domain impact

None. The only back-end change is `GET /api/users` (Identity, read only).

Glossary additions in CLAUDE.md: **View** (a VM list's search, filters, sort and columns, kept in the page address).

## Acceptance criteria

1. Opening any page while signed out shows the sign-in page; after signing in, the person lands on the page they asked for (the VM list by default).
2. The sign-in request sends only the username: a test checks the request body, and the password is in no request, storage or log.
3. Sign out ends the session and shows the sign-in page.
4. The VM list searches as the person types (after a short pause), filters by zone, environment, OS, product and product type, sorts by clicking a column header, and pages.
5. Search, filters, sort, columns and page are in the address: reloading or opening the same address shows the same view, and Back after opening a VM returns to it.
6. The column picker adds and removes VM columns and up to 10 product columns. A product column shows every installed version on that VM, sorted as versions. The choice is remembered for the next visit.
7. Search corrections are shown above the results.
8. Every data view (VM list, VM page, the three catalogue lists, audit log, pickers) shows loading, empty and error states, and works with the keyboard alone.
9. The new-VM form registers a VM and opens its page. Validation errors from the API (400) and conflicts (409, such as a taken name) are shown next to the form. A draft survives leaving for the Zones page and coming back.
10. Each section of the VM page saves on its own, through its own API call, and shows the saved value.
11. Software can be installed (with the picker, including adding a new product on the spot), edited and uninstalled from the VM page.
12. The VM page's History section lists the VM's and its software's changes, newest first.
13. Deleting a VM needs its machine name typed; the Delete button stays disabled until it matches (ignoring case).
14. Zones, operating systems and products can be listed, created, edited and deleted. Products can be filtered by type.
15. Deleting something in use shows the number of VMs that use it and a link to the VM list filtered by it.
16. The audit log lists entries newest first and filters by person, action, item type and dates, with paging. `GET /api/users` lists users for the person filter, and needs a signed-in user.
17. The UI follows the computer's light or dark setting.
18. The full check passes (lint, tests and build for web; all .NET tests).

## Test plan

Written first, each seen failing before its code.

- **Api (xUnit):** `UserEndpointTests`: list sorted by display name, 401 when signed out (16).
- **Web (Vitest + Testing Library, fake API through a stubbed `fetch`):**
  - `api/client.test.ts`: problem details become typed errors; 401 raises the signed-out event; JSON is camelCase with enums as strings.
  - `SignInPage.test.tsx` (1, 2), `AppShell.test.tsx` (3, 8 menu keyboard, 17).
  - `VmListPage.test.tsx` (4, 5, 7, 8), `ColumnPicker.test.tsx` (6), `versionSort.test.ts` (6).
  - `NewVmPage.test.tsx` (9), `VmPage.test.tsx` (10, 12, 13), `SoftwareSection.test.tsx` (11), `ProductPicker.test.tsx` (5 ranking, 11 add on the spot).
  - `ZonesPage.test.tsx`, `OperatingSystemsPage.test.tsx`, `ProductsPage.test.tsx` (14, 15).
  - `AuditLogPage.test.tsx` (16).
  - Keyboard checks use `userEvent.tab()` and role queries, so controls must have accessible names.
- **Manual, during Check:** run the API and web, walk sign-in, search, VM edit, software install, delete with confirm and audit log in headless Chromium, and attach screenshots in light and dark.

## Changes by layer

- **Application:** `Identity/SessionService.ListUsersAsync` (or a small `UserQueryService`), `IUserRepository.ListAsync`.
- **Infrastructure:** `UserRepository.ListAsync`.
- **Api:** `Controllers/UsersController.cs` (`GET /api/users`).
- **web:**
  - `package.json`: Fluent UI, icons, react-router, TanStack Query; `@testing-library/user-event` for tests.
  - `src/api/`: `client.ts` (fetch wrapper, problem details, 401), and one module per resource: `session.ts`, `users.ts`, `zones.ts`, `operatingSystems.ts`, `products.ts`, `virtualMachines.ts`, `software.ts`, `audit.ts`, with typed results.
  - `src/app/`: `App.tsx` (router, theme, query client), `AppShell.tsx`, `RequireSignIn.tsx`.
  - `src/pages/`: `SignInPage`, `VmListPage`, `NewVmPage`, `VmPage` (with `sections/`), `ZonesPage`, `OperatingSystemsPage`, `ProductsPage`, `AuditLogPage`.
  - `src/components/`: `ColumnPicker`, `ProductPicker`, `ConfirmDelete` (simple and type-the-name), `InUseMessage`, `DataState` (loading, empty, error), `Pager`.
  - `src/lib/`: `viewParams.ts` (address ⇄ view), `versionSort.ts`, `fuzzyRank.ts`, `draft.ts`.
  - Remove the placeholder health page.
- **Docs:** CLAUDE.md (UI section, `GET /api/users`, the View term), README (how to run the UI).

## Out of scope

- Real password checks, SSO and roles (step 5). Showing sign-ins in the audit log (needs an administrator role).
- Named views saved on the server.
- Sorting or filtering by a product version column.
- Retiring VMs instead of deleting them.
- Applications, components, placements and endpoints (step 4).
- Hosting the built UI from the API or any deployment work.
- Browser end-to-end tests in CI.

## Risks and open questions

- **TypeScript 7 is new.** If Fluent UI's or react-router's type definitions don't compile under it, I'll pin TypeScript 6 for the web project and note it here.
- **Bundle size.** Fluent UI adds a few hundred KB; fine for an internal tool. Pages are split so the first screen loads quickly.
- **Depends on PRs 3 and 003's PR.** This plan's code goes on top of both and merges after them.
- **Fuzzy ranking in the picker** fetches all products. Fine at today's size (hundreds); revisit if the catalogue grows past a few thousand.

## Plan changes

- (Do) The product picker is our own ARIA combobox rather than Fluent's `Combobox`, so the ranking and the "Add product" option are fully ours and it behaves the same in tests and browsers.
- (Do) Close spellings in the picker also match a mistyped start of a word ("elastcs" finds Elasticsearch), because people pick while still typing.
- (Do) Dialogs stay mounted and only open and close. Unmounting an open Fluent dialog left the rest of the page hidden from screen readers.
- (Do) Busy buttons use `disabledFocusable`, so focus stays put while saving.
- (Do) Audit log links: VM and software entries go to the VM page (which says when the VM no longer exists); zone, OS and product entries link to their list only while the item still exists.
- (Do) Pages after the first screen are lazy-loaded. Fluent UI still makes the first chunk about 190 kB gzipped, so the build's size warning limit is raised to 800 kB with a comment.
- (Do) Links inside the app use an `AppLink` component (a Fluent link driven by the router).
- (Act) Tab order is checked in the headless-browser walk-through, not in Vitest: Fluent's focus manager adds hidden tab stops that jsdom can't follow. Vitest checks keyboard use by focusing controls and pressing keys.
- (Act) Leaving a page from inside a dialog ("Show them" in the in-use message) closes the dialog first and navigates once the page is visible again (`afterDialogsClose`).

## Status

Approved by Rob on 2026-12-21. Done on 2026-12-21: reviewed, see `review.md`.
