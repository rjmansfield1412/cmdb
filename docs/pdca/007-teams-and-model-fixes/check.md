# Check results: 007 teams and model fixes

## 2026-12-23

`node scripts/check.mjs`: all checks passed. .NET has 421 tests (Domain 159, Application 62, Infrastructure 122, Api 78); web has 189 (161 before). No build or lint warnings.

Acceptance criteria coverage:

1. `TeamTests`, `CatalogRulesServiceTests`, `TeamEndpointTests`, `TeamsPage.test.tsx`
2. `InventoryRulesServiceTests`, `RepositoryTests` (foreign keys), `TeamEndpointTests`, `TeamsPage.test.tsx`: says what a team that cannot be deleted still owns
3. `VirtualMachineTests`, `BusinessApplicationTests`, `VirtualMachineEndpointTests`, `ApplicationEndpointTests`, `VmPage.test.tsx`, `ApplicationPage.test.tsx`
4. `TeamEndpointTests`, `SearchTests`
5. `OwnerMigrationTests`
6. `SearchTests`, `ApplicationSearchTests`, `VmListPage.test.tsx`, `ApplicationListPage.test.tsx`
7. `ApplicationUseCaseTests`
8. `OperatingSystemsPage.test.tsx` and `ProductsPage.test.tsx`: editing something in use
9. `AuditRecordingTests`
10. `BusinessApplicationTests`, `ApplicationUseCaseTests`, `ApplicationEndpointTests`
11. `BusinessApplicationTests`, `ApplicationUseCaseTests`
12. `AuditEndpointTests`, `ApplicationEndpointTests`, `VmPage.test.tsx`, `ApplicationPage.test.tsx`
13. `TeamEndpointTests`, `AuditLogPage.test.tsx`
14. `TeamsPage.test.tsx`, `TeamPicker.test.tsx`, and the walk-through below
15. `TeamPicker.test.tsx`
16. This run

### In a real browser

The real app and API in headless Chromium, once in light and once in dark, each on a new database. It added a missing team from the new VM form by keyboard, picked an owner despite a typing mistake, filtered the VM list by owner, renamed an OS release in use (refused until ticked), was refused deleting a team that owns an application, deleted a VM and opened its old address, and read the review reason, the audit entries and an unknown address. All steps worked. The page was never left hidden from screen readers, and the Teams page and the new VM form don't overflow at phone width (390 px).

It also showed that the app keeps query answers for 30 seconds, so a usage count could be out of date. Usage is now read again each time, with a test.

## 2026-12-23, after the first review

`node scripts/check.mjs`: all checks passed. .NET has 424 tests, web has 193.
