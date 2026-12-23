# 006: Application screens (step 4, part 2 of 2)

## Goal

Give people screens for the applications that plan 005 stores: find an application, see and edit what it is made of and where it runs, see what is affected if something fails, and get a warning before a change that affects applications.

Source: the step 4 review with Rob on 2026-12-21 (`step4-grill-summary.md` in the project's shared `cmdb/` folder). It builds on plan 005 (PR 5) and is built after that merges.

## Lessons applied

- **Never unmount an open dialog** (004): every new dialog stays mounted, and pages are left with `afterDialogsClose`.
- **Every control fed by the API needs loading, empty and error states** (004): this includes the impact lists inside warnings.
- **Write the tests for a layer before its code** (002): each screen's tests are seen failing first.
- **"Set or clear" inputs must be sent explicitly** (005): clearing an external domain or a software link sends `null`.

## Decisions this plan makes (please check these)

These weren't covered in the reviews.

1. **An application's page is split into sections, like a VM's**, each edited on its own. Each component is a card holding its placements and URLs.
2. **If a warning can't load the list of affected applications, it says so and offers Try again.** The person can still go ahead, because the CMDB never blocks recording what really happened.
3. **Changing a VM's environment asks for confirmation only when applications run on the VM.** Otherwise it saves straight away, as now.
4. **Uninstalling software says that linked applications will be marked as needing review**, but doesn't name them. It appears when any application runs on that VM. Naming them would need an API change.
5. **"Mark as reviewed" clears every reason shown on the page**, with one button and no confirmation. It is recorded in the application's history.
6. **After "Copy to another zone", the new application's page opens** and lists the dependencies and URLs that were left out. The list goes when it's dismissed or the page is left.
7. **URLs are shown as links that open in a new tab.**

## Screens

### Applications (new, in the left-hand menu under Virtual machines)

- A list with name, zone, owner, number of components and a "Needs review" badge. DTA in three zones is three rows.
- One search box over names, owners, descriptions, components, products and URLs, with typo corrections shown above the results as on the VM list.
- Filters for zone, environment and needs review. Sorting by name, zone or owner. Paging. All of it is kept in the page address, so it can be bookmarked or shared.
- **New application** asks for name, zone, owner and description, then opens the new application's page.

### Application page (new)

- **Needs review** banner at the top when there are reasons: what happened, when and who, with Mark as reviewed.
- **Name**, **Zone** (read-only), and **Owner and description**.
- **Components:** add, edit and remove. Each shows its type and product, plus:
  - **Runs on:** VMs with their environment and linked software. The VM picker searches as you type and offers only VMs in the application's zone. The software list then offers what's installed on that VM, limited to the component's product if it has one.
  - **URLs:** the URL, External or Internal, environment, site name and the VMs behind it. "No VMs in this environment" is shown when there are none.
- **Depends on** and **Used by.** Adding a dependency offers only applications in the same zone.
- **If this fails:** every application affected, with the route, such as "Billing, through Customer Portal and Elasticsearch".
- **History:** its changes, newest first.
- **Copy to another zone** and **Delete**. Delete lists the applications that depend on it and needs its name typed.

### Changes to existing screens

- **VM page:** a new **Applications** section shows the VM's environment, the applications and components on it, and everything affected indirectly, with routes.
- **Deleting a VM** lists the affected applications in the confirmation, and points out components that would lose their only VM. If another change got in first (409), the message offers Try again.
- **Changing a VM's environment:** see decision 3. The warning says the applications stay on the VM and will be marked as needing review.
- **VM list:** the search also finds application names and URLs, and the column picker gains an optional **Applications** column.
- **Zones page:** an External domain column, and a field for it in the zone's dialog. If the name saves but the domain is refused, the dialog stays open with the message, and trying again doesn't create the zone twice.
- **"In use" messages** for zones count applications as well as VMs, with links to both. For products, components aren't searchable by product id, so the message says that applications may use it.
- **Audit log:** application entries link to the application's page.

## Domain and API impact

None planned. The screens use the API from plan 005.

## Acceptance criteria

1. The Applications page searches, filters, sorts and pages. Its view is in the address, and Back from an application returns to it.
2. DTA in three zones appears as three rows with their zones.
3. Typo corrections appear above the results, and "Needs review" shows as a badge and works as a filter.
4. A new application can be created, and a refused one (such as a name already taken in the zone) shows why and keeps what was typed.
5. Name, and owner and description, save separately. The zone has no Edit button.
6. Components, placements, URLs and dependencies can be added, edited where the API allows it, and removed. Refusals appear next to the form.
7. The VM picker and the dependency picker offer only items in the application's zone, and the software list follows the component's product.
8. Each URL shows the VMs behind it, or says there are none.
9. The review banner lists every reason, and Mark as reviewed sends exactly the reasons shown.
10. "If this fails" and the VM's Applications section list direct and indirect effects with routes, and the VM's section shows its environment.
11. Deleting a VM or an application warns with what's affected and needs the name typed. If the list can't load, the warning says so.
12. Changing a VM's environment warns first if applications run on it. Cancelling changes nothing.
13. Uninstalling software mentions the review when applications run on the VM.
14. Copying opens the new application and lists what was left out and why.
15. The VM list has an optional Applications column, remembered and kept in the address like the others.
16. A zone's external domain can be set, changed and cleared from the Zones page.
17. A zone that can't be deleted because applications use it says so, with a link to them.
18. The audit log filters by and links to applications.
19. Every new view has loading, empty and error states and works with the keyboard, in light and dark.
20. The full check passes.

## Test plan

Vitest, rendering the whole app at an address against the fake API, written before each screen. Numbers are acceptance criteria.

- `ApplicationListPage.test.tsx` (1, 2, 3, 19), `NewApplicationPage.test.tsx` (4)
- `ApplicationPage.test.tsx` (5, 9, 10, 11, 14), `ComponentsSection.test.tsx` (6, 7, 8), `DependenciesSection.test.tsx` (6, 7)
- `VmPage.test.tsx` (10, 11, 12), `SoftwareSection.test.tsx` (13), `VmListPage.test.tsx` (15)
- `ZonesPage.test.tsx` (16, 17), `ProductsPage.test.tsx` (in-use message), `AuditLogPage.test.tsx` (18)
- **By hand, during Check:** the real app in a headless browser with DTA in three zones: create, place, copy, delete a VM and review. Checks the keyboard path, and light and dark (19), with screenshots for you.

## Changes by layer

- **web only.**
  - `api/applications.ts` and types; `virtualMachines.ts` gains impact; `zones.ts` gains the external domain.
  - `pages/ApplicationListPage`, `NewApplicationPage`, `ApplicationPage` with `pages/application/` for its sections.
  - `components/Impact.tsx` (shared by both pages and the warnings), `VmPicker` and `ApplicationPicker` in `components/SearchPicker.tsx`. The address handling in `viewParams.ts` is shared with the new list.
  - Edits to the VM, VM list, Zones, Products and Audit log pages, the menu and the routes.
- **Docs:** CLAUDE.md (screens and shared components), README (menu), LESSONS.

## Out of scope

- A dependency diagram, and one search box across VMs and applications.
- Versions of in-house applications, Kubernetes clusters as hosts, and tenants.
- Roles (step 5).

## Risks and open questions

- **Size.** The application page is the largest screen so far. If the pull request gets too big to review comfortably, copy and the zone changes can be split out.
- **The affected list can go out of date** while a warning is open. The API applies the change to whatever is true when it saves, so anything new is still marked as needing review.

## Status

Approved by Rob on 2026-12-22. Done: reviewed twice, second verdict APPROVE (`review.md`).

### Changes made while building

- The shared impact components are in one file, `components/Impact.tsx`, and both pickers in `components/SearchPicker.tsx`, on a shared `ComboBox` that the product picker now uses too.
- `HistorySection`, `Section`, `SearchCorrections` and `SortHeaderCell` moved to `components/`, because the VM and application pages share them.
- An in-use product that no VM has installed is reported as used by an application component, since nothing else can refer to it.
- The test setup now gives jsdom enough layout for Fluent to focus a dialog's first field. Without it, a dialog in a test turned invisible to screen readers a quarter of a second after opening, and slow runs failed. Browsers were never affected.
