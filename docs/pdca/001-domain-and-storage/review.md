# 001: Review

Reviewer: `pdca:reviewer` agent, 2026-12-17, on the staged change after the first green check.

```
VERDICT: APPROVE

FINDINGS
- [MINOR] src/Cmdb.Infrastructure/Persistence/Configurations/VirtualMachineConfiguration.cs:15 (also AvailabilityZoneConfiguration.cs:15, SoftwareComponentConfiguration.cs:18) — Case-only renames are silently not persisted. MachineName, AvailabilityZoneName and ComponentVersion override Equals case-insensitively, and EF Core's default ValueComparer for a converted property uses that Equals, so DetectChanges sees `web-01` -> `WEB-01` (or version `2019 cu12` -> `2019 CU12`) as unchanged and skips the UPDATE with no error. Fix: give each converted value-object property an ordinal comparer, and add a RepositoryTests case that renames `web-01` -> `WEB-01` and reloads.
- [MINOR] docs/pdca/001-domain-and-storage/plan.md (AC 7 and Risks) — Plan text drifted from the code: AC 7 names `IsMachineNameTaken`/`IsZoneNameTaken`, the code provides `GetByNameAsync` plus `InventoryUniquenessService.Ensure*AvailableAsync`; Risks says migrations live in `Persistence/Migrations/Sqlite` but they are in `Persistence/Sqlite/Migrations`.
- [NIT] src/Cmdb.Domain/Inventory/VirtualMachine.cs:54 — `MoveToAvailabilityZone` (and `Register`) accept any id. An unknown zone only surfaces as a DbUpdateException from the FK. In step 3, have the application use case load the zone first so a missing zone becomes a clean 404/400.

ACCEPTANCE CRITERIA
1–10 — MET (details in the original review; AC 7 met under different names).

NOTES
DDD shape is clean: aggregates reference each other only by id, invariants live in the aggregate, value objects are immutable, one repository per aggregate root, EF mapping is fluent-only in Infrastructure.
No optimistic concurrency token yet; consider a concurrency stamp when step 3 exposes editing.
```

## Response

- Case-only renames: **fixed**. Added a failing test, confirmed it failed (`Expected "WEB-01", Actual "web-01"`), then added ordinal value comparers in `Converters.cs`. No migration change needed.
- Plan drift: **fixed** in `plan.md`.

## Follow-ups (step 3)

- Application use cases must check the availability zone exists before assigning it to a VM, returning 404/400 rather than a database error.
- Add an optimistic concurrency token to `VirtualMachine` and `AvailabilityZone` when editing is exposed over HTTP.

## Second review: mandatory availability zone (2026-12-17)

Verdict: **APPROVE**. Domain, EF mapping, regenerated migration (NOT NULL, FK Restrict), tests, plan and glossary all agree the zone is mandatory. One NIT: test helpers keep a nullable `zone` parameter that defaults to a freshly created zone; left as is.

## Third review: revision 2 (2026-12-19)

Verdict: **APPROVE**, with four MINOR and three NIT findings. Summary and response:

| Finding | Response |
| --- | --- |
| MINOR: one `SaveChangesAsync` covered three FK deletes, so one FK regressing to Cascade would go unnoticed | Fixed: each delete is saved and asserted separately. |
| MINOR: `UpdateSoftware` could swap the product under the same id, beyond "version and path" | Fixed: signature is now `(id, version, installPath)`; swapping products is uninstall + install. |
| MINOR: plan named `Environment` and `VmOperatingSystem`, code has `DeploymentEnvironment` and two properties | Fixed: recorded under "Plan changes" with reasons. |
| MINOR: OS list ordering comment didn't match the key-based ordering | Fixed: comments now state the real order. Step 3 may sort explicitly in the list query. |
| NIT: U+001F in user text could collide catalogue keys | Fixed: all guarded text rejects control characters (test added). |
| NIT: "including case" comment on the raw-SQL unique-index test was wrong | Fixed. |
| NIT: catalogue uniqueness lives in an Inventory service | Follow-up: consider a `CatalogRulesService` in step 3. |

Full check green after fixes (60 domain, 17 infrastructure, 5 API, 2 application, 2 web tests).

## Follow-ups (step 3)

- Application use cases must call `InventoryRulesService.EnsureReferencesExistAsync` and the uniqueness checks before saving, so users get 400/409 rather than database errors.
- Consider splitting catalogue uniqueness into a `CatalogRulesService` in `Cmdb.Domain.Catalog`.
- Consider renaming `ComponentVersion` to `SoftwareVersion` now that "component" is gone from the glossary.
- Sort the OS catalogue list explicitly (family, name, numeric version) for the UI.
