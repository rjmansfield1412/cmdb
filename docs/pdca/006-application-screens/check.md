# 006: Check results

## 2026-12-22, first green run

`node scripts/check.mjs`: all checks passed. .NET tests are unchanged from 005; web has 153 (109 before). No build or lint warnings.

Acceptance criteria coverage (files are under `web/src/pages`):

1. `ApplicationListPage.test.tsx`: searches as you type; filters; sorts and pages; returns to the same results
2. `ApplicationListPage.test.tsx`: shows one row per zone
3. `ApplicationListPage.test.tsx`: shows corrections; badge; filters by review
4. `NewApplicationPage.test.tsx`
5. `ApplicationPage.test.tsx`: shows its sections, with a zone that cannot be edited; saves separately
6. `ComponentsSection.test.tsx`, `DependenciesSection.test.tsx`
7. `ComponentsSection.test.tsx`: places a component on a VM in its zone; `DependenciesSection.test.tsx`: offers other applications in the zone
8. `ComponentsSection.test.tsx`: shows each component with its VMs, URLs and the VMs behind them
9. `ApplicationPage.test.tsx`: lists every review reason and clears exactly those shown
10. `ApplicationPage.test.tsx`: lists what is affected if it fails; `VmPage.test.tsx`: lists the applications on it
11. `ApplicationPage.test.tsx` and `VmPage.test.tsx`: before deleting; when the list cannot be loaded
12. `VmPage.test.tsx`: warns before changing the environment, and changes nothing when cancelled
13. `SoftwareSection.test.tsx`: mentions the review only when applications run on the VM
14. `ApplicationPage.test.tsx`: copies to another zone, opens the copy and lists what was left out
15. `VmListPage.test.tsx`: shows an optional column of applications
16. `ZonesPage.test.tsx`: external domain of a zone
17. `ZonesPage.test.tsx`: a zone in use by applications
18. `AuditLogPage.test.tsx`: filters by applications and links to their pages
19. Loading, empty and error cases in the files above, and the walk-through below
20. This run

### In a real browser

The real app and API in headless Chromium: set three zone domains, created DTA in EU with two components, three VMs, an External and an Internal URL and a dependency, had a URL on the wrong domain refused, copied DTA to US-East and US-West, cancelled and then made an environment change, deleted a VM, marked DTA as reviewed, was refused deleting a zone in use, and deleted DTA. All steps worked, in light and dark. The page was never left hidden from screen readers, and nothing overflowed at phone width (390 px).

## 2026-12-22, after the first review

`node scripts/check.mjs`: all checks passed. Web has 158 tests.

The walk-through above was repeated on the fixed code. A second one, by keyboard alone, added a component with a product and placed it on one of 25 VMs: the list shows in full over the dialog, the 16th option scrolls into view, and Escape closes the list but not the dialog.

Known, and unchanged since 004: focus returns to the top of the page after a dialog closes, not to the button that opened it.

## 2026-12-22, after the second review

`node scripts/check.mjs`: all checks passed. Web has 161 tests.
