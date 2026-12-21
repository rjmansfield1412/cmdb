# 004: Review

Reviewer: `pdca:reviewer` agent, 2026-12-21, on the uncommitted change on top of plan 003 (`git diff HEAD`).

```
VERDICT: REQUEST_CHANGES

FINDINGS
- [MAJOR] web/src/components/ReturnLink.tsx:9 (and web/src/lib/returnTo.ts:3) — Open redirect. ReturnLink only checks `startsWith('/') && !startsWith('//')`. safeReturnTo goes further but still lets a tab or newline through. With `/zones?returnTo=%2F%09%2Fevil.example` the page shows the "go back to the new virtual machine" link. Its href is `/\t/evil.example`, and the browser drops the tab, so it reads `//evil.example`. React Router does not catch this: its `removeDoubleSlashes` only merges slashes that sit next to each other. A left click calls `history.push`, `pushState` throws SecurityError, and react-router then calls `window.location.assign(url)` (node_modules/react-router/dist/development/lib/router/history.js:309-313). Middle-click follows the href. On the sign-in page the same bypass goes through `navigate(..., { replace: true })` / `<Navigate replace>`. There `replaceState` throws with no fallback, so the result is a broken page, not a redirect. Fix: one shared helper that rejects control characters and backslashes and requires `new URL(value, location.origin).origin === location.origin`. Use it in ReturnLink too, and add tests for `/\t/x`, `/\n/x` and `/\x`. Today's test only covers `//` and `https:`.
- [MAJOR] web/src/pages/vm/SoftwareSection.tsx:38-46 — Adding a product on the spot creates it, but the created product is not kept in the `adding` draft, and `productsKey` is never invalidated. (a) If the install fails after the product was created (for example a 400 on the version, or a 409 because that product and version are already installed), pressing Install again POSTs the product a second time. That gets a 409 "name taken" and the person is stuck. (b) The new product stays out of the picker, the VM list's Product filter, the column picker and the Products page until the cache goes stale and is refetched. The picker stays mounted, so it keeps offering "Add product X", which then gets a 409. Fix: after `createProduct`, store the result as `adding.product` (or split it into its own mutation) and invalidate `productsKey`. Add a test for "install fails after creating the product, retry sends only the install".
- [MAJOR] web/src/pages/VmListPage.tsx:183-221, web/src/components/ColumnPicker.tsx:86, web/src/pages/vm/SoftwareSection.tsx:158, web/src/pages/VmPage.tsx:62,102 — Pickers have no loading or error state (AC8 names pickers explicitly, and CLAUDE.md requires these states).
  - The zone, OS and product filter selects come up silently empty when their query fails.
  - ColumnPicker says "No products match." while products are still loading or have failed.
  - ProductPicker gets `products.data ?? []`, so if the load fails it offers only "Add product …", which leads to duplicate-name 409s.
  - The VM page's zone and OS editors quietly fall back to the current value only.
  - No test asserts any loading state. Nothing tests the error state of the VM page (other than 404), the OS page, the Products page or any picker.
  - The test plan's keyboard checks (`userEvent.tab()`) were not written; keyboard is tested only for the menu and the product picker.
  Fix: show "Loading…" and disable the control, or show an ErrorMessage with retry. Add tests for each.
- [MINOR] web/src/pages/ZonesPage.tsx:25, OperatingSystemsPage.tsx:37, ProductsPage.tsx:30, web/src/app/queries.ts:15 — Catalogue edits only invalidate their own list. VM search rows and VM pages show zone, OS and product names, so a rename shows the old name for up to the 30 s staleTime. `auditKey` is never invalidated anywhere, so going back to the audit log within 30 s of a change can leave that change out. Fix: also invalidate `vmsKey` after catalogue updates and deletes, and invalidate `auditKey` after every mutation (for example from a `MutationCache` `onSuccess`).
- [MINOR] web/src/pages/VmListPage.tsx:246-250 — A page past the last one (an old bookmark, or deleting the only VM on the last page) shows the empty message. When unfiltered that message wrongly says "No virtual machines yet", and the Pager is hidden, so there is no way back. Fix: when `items` is empty but `totalCount > 0`, keep the Pager or clamp the page.
- [MINOR] web/src/pages/NewVmPage.test.tsx — AC9 covers 400 validation errors, but only the 409 case is tested. The planned `api/client.test.ts` (problem details become `ApiError`, a 401 fires the listener, field errors become the message) was not written; client.ts is only covered indirectly.
- [NIT] web/src/components/EditableSection.tsx:60-67, web/src/pages/vm/SoftwareSection.tsx:70-83 — The buttons sit inside the `<h2>`, so the headings' accessible names are "Name Edit name" and "Software Add software". Move the buttons out of the heading. Also web/src/app/AppShell.tsx:78: `aria-label` on a plain `<span>` is ignored by assistive technology. Use visually hidden "Signed in as" text instead.
- [NIT] web/src/lib/viewParams.ts:78,97 — An address without `cols` falls back to the reader's own saved columns. A link shared by someone using the default columns therefore shows different columns to someone who saved their own, which is weaker than AC5's "same view". Consider always writing `cols` once columns have been saved.

ACCEPTANCE CRITERIA
1–7, 9–18 — MET (9: the 400 case untested; 11: the retry path broken, see above).
8. Every data view, pickers included, has loading, empty and error states and works by keyboard — NOT MET (see the pickers finding; no loading-state tests, no tab-order tests)

NOTES
The back-end addition is clean: Domain gets only the interface method, the service lives in Application, the controller stays thin, and the global sign-in requirement is covered by a test. The 401 handling and the session cache are sound. The debounced search correctly uses `useEffectEvent` and replace navigation, and Back restores the box text.
"Show them" in the in-use message navigates away while the alertdialog is still open. That unmounts an open Fluent dialog, the exact case the plan's lesson warns about. Check that the VM list is not left `aria-hidden` after following it.
```

(The per-criterion evidence list is shortened above; every criterion other than 8 was MET.)

## Response

| Finding | Response |
| --- | --- |
| MAJOR: return address bypass with a tab, newline or backslash | Fixed: `safeReturnTo` refuses control characters and backslashes and checks the address resolves to this site; `ReturnLink` uses it too. Tests: `returnTo.test.ts` (9 refused forms) and `ZonesPage.test` "only links back to addresses inside the app". |
| MAJOR: new product created twice when the install is retried; picker not refreshed | Fixed: the created product is kept in the form and the product list is refreshed. Test "does not add a new product twice when the install fails and is tried again" (one product POST, two install POSTs, and the picker then offers Rancher, not "Add product"). |
| MAJOR: pickers without loading and error states | Fixed: a `QuerySelect` drop-down (disabled with "Loading…", error with Try again) for every API-fed drop-down: VM list filters, new-VM form, VM page zone and OS editors, audit person filter. The column picker shows loading and error; the product picker shows both and offers no "Add product" until the catalogue has loaded. Tests for loading and retry in the new-VM form and VM list, the column picker error, the product picker error and retry, and load errors on the VM, OS and Products pages. |
| MAJOR (part): keyboard checks | Tab order through the search box and filters is checked in a real browser (the walk-through), because Fluent's focus manager adds hidden tab stops that jsdom can't follow. Vitest adds "sorts and opens a VM from the keyboard". |
| MINOR: stale names and audit log after changes | Fixed: every successful change marks the audit log stale (a `MutationCache` in `createQueryClient`; the VM page's section saves do the same). Catalogue changes also refresh everything about VMs. Test "refreshes the audit log and the VM list after a change". |
| MINOR: page past the end | Fixed: says "This page is past the end of the results." and keeps the pager. Test added. |
| MINOR: 400 untested; no client tests | Fixed: `api/client.test.ts` (7 tests) and the 400 case in `NewVmPage.test`. |
| NIT: buttons inside headings; `aria-label` on a span | Fixed: buttons sit beside the headings; "Signed in as" is visually hidden text. |
| NIT: shared links without `cols` use the reader's saved columns | Not changed. Saved columns are a personal layout; a link always carries the search, filters, sort and page, and carries the columns whenever the sharer changed them. Writing the default columns into every address would make every link long for little gain. |
| NOTE: "Show them" leaves the next page hidden | Confirmed in the browser walk-through, and fixed: the link closes the dialog first and navigates once the page is visible again (`afterDialogsClose`). The walk-through now checks it. |

Browser walk-through after the fixes (headless Chromium, real API, light and dark): all checks pass, including the tab order, "Show them", and the page staying visible to screen readers after each dialog.
