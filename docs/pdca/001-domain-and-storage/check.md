# 001: Check results

## 2026-12-17, first green run

`node scripts/check.mjs`: all checks passed.

| Project | Tests |
| --- | --- |
| Cmdb.Domain.Tests | 50 passed |
| Cmdb.Application.Tests | 2 passed |
| Cmdb.Infrastructure.Tests | 12 passed |
| Cmdb.Api.Tests | 5 passed |
| web (Vitest) | 2 passed |

Build has no warnings (warnings are errors). Lint and web build passed.

Acceptance criteria coverage:

1. `MachineNameTests`
2. `VirtualMachineTests.Register_sets_details`, `Rename_move_and_update_details`
3. `VirtualMachineTests` (install, update, uninstall, duplicate and second-OS cases)
4. `AvailabilityZoneTests`
5. `RepositoryTests.Virtual_machine_round_trips_with_its_software_inventory`, `Changes_to_a_loaded_vm_and_its_inventory_are_saved`, `Zones_round_trip_and_are_found_by_name_ignoring_case`
6. `RepositoryTests.Database_rejects_duplicate_machine_names_regardless_of_case`, `Database_rejects_duplicate_zone_names_regardless_of_case`
7. `InventoryUniquenessServiceTests`, `RepositoryTests.Vms_in_a_zone_are_counted_and_block_deleting_the_zone`
8. `DependencyInjectionTests`
9. `DatabaseStartupTests.Startup_creates_the_database_and_applies_migrations`
10. `ArchitectureTests` in Domain, Application and Api test projects

## 2026-12-17, after review fixes

`node scripts/check.mjs`: all checks passed. Cmdb.Infrastructure.Tests now has 13 tests (added `Case_only_changes_to_names_and_versions_are_saved`, which failed before the fix). Other counts unchanged.

## 2026-12-17, after making the availability zone mandatory

`node scripts/check.mjs`: all checks passed. Domain tests 51 (added `A_vm_must_be_in_an_availability_zone`), infrastructure tests 14 (added `Database_rejects_a_vm_in_an_unknown_zone`), API 5, Application 2, web 2.

## 2026-12-19, revision 2 (catalogues, fixed environments, required OS)

`node scripts/check.mjs`: all checks passed.

| Project | Tests |
| --- | --- |
| Cmdb.Domain.Tests | 60 passed |
| Cmdb.Application.Tests | 2 passed |
| Cmdb.Infrastructure.Tests | 17 passed |
| Cmdb.Api.Tests | 5 passed |
| web (Vitest) | 2 passed |

Acceptance criteria (revision 2) coverage:

1. `MachineNameTests`
2. `VirtualMachineTests.Register_sets_details`, `Zone_environment_and_operating_system_are_required`, `Rename_move_and_change_environment_os_and_details`
3. `VirtualMachineTests` install, update, uninstall and duplicate cases
4. `OsCatalogEntryTests`
5. `ProductCatalogEntryTests`
6. `AvailabilityZoneTests`
7. `RepositoryTests` round trips for VMs, zones and both catalogues
8. `RepositoryTests.Database_rejects_*` (duplicate names and keys, unknown references, duplicate product version)
9. `InventoryRulesServiceTests.Things_in_use_cannot_be_deleted`, `RepositoryTests.Usage_counts_and_rules_service_block_deleting_things_in_use`
10. `DependencyInjectionTests`
11. `DatabaseStartupTests`
12. `ArchitectureTests` in Domain, Application and Api test projects
