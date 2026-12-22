# 005: Check results

## 2026-12-21, first green run

`node scripts/check.mjs`: all checks passed.

| Project | Tests |
| --- | --- |
| Cmdb.Domain.Tests | 143 passed |
| Cmdb.Application.Tests | 56 passed |
| Cmdb.Infrastructure.Tests | 107 passed |
| Cmdb.Api.Tests | 72 passed |
| web (Vitest) | 109 passed |

Build has no warnings (warnings are errors). Lint and web build passed.

Acceptance criteria coverage:

1. `ApplicationEndpointTests.An_application_can_be_created_read_changed_and_deleted`, `ApplicationRulesServiceTests.Names_are_unique_within_a_zone_only`
2. `ApplicationEndpointTests.Components_placements_and_software_links`, `BusinessApplicationTests.Component_names_are_unique_ignoring_case`
3. `ApplicationRulesServiceTests.Components_are_placed_only_on_vms_in_the_same_zone`, `Linked_software_must_be_on_the_vm_and_match_the_components_product`
4. `EndpointUrlTests`, `ApplicationRulesServiceTests.A_url_is_unique_in_its_zone_and_an_external_one_everywhere`, `ApplicationEndpointTests.Endpoint_urls_are_checked_and_list_the_vms_in_their_environment`
5. `ApplicationUseCaseTests.An_endpoint_lists_only_the_vms_in_its_environment`
6. `ApplicationRulesServiceTests.Dependencies_stay_in_the_zone_and_may_form_a_cycle`, `ApplicationEndpointTests.Dependencies_impact_and_deleting_a_vm_end_to_end`
7. `ApplicationUseCaseTests` (deleting a VM, environment change, uninstalling, deleting an application), `ApplicationPersistenceTests.Losing_a_vm_its_software_or_a_dependency_saves_together_with_the_delete`
8. `ApplicationUseCaseTests.Only_a_real_environment_change_flags_the_application`, `Uninstalling_software_flags_the_application_but_upgrading_it_does_not`
9. `BusinessApplicationTests.Marking_as_reviewed_clears_only_the_reasons_seen`, `ApplicationUseCaseTests.Marking_as_reviewed_clears_what_was_seen_and_is_recorded_once`
10. `ApplicationUseCaseTests.Copying_to_another_zone_takes_what_can_be_shared_and_lists_the_rest`, `ApplicationEndpointTests.Copying_reports_what_was_left_out`
11. `ImpactCalculatorTests`, `ApplicationUseCaseTests.Impact_of_a_vm_lists_what_runs_on_it_then_what_depends_on_that`
12. `ApplicationSearchTests`, `ApplicationSearchServiceTests`
13. `ApplicationSearchTests.Vms_are_found_by_application_name_and_by_url_in_its_environment`, `Vm_rows_list_their_applications`
14. `VirtualMachineEndpointTests.The_zone_cannot_be_changed`, `VmPage.test.tsx`
15. `InventoryRulesServiceTests.Zones_and_products_used_only_by_applications_cannot_be_deleted`, `ApplicationEndpointTests` (409s)
16. `ApplicationUseCaseTests.Every_change_to_an_application_writes_one_entry_against_it`, `A_refused_change_saves_and_records_nothing`
17. `ApplicationPersistenceTests` (one case per index and foreign key), `ApplicationSearchTests.Upgrading_an_existing_database_keeps_its_vms_and_zones`
18. The existing architecture tests
19. `ApplicationRulesServiceTests.External_urls_must_be_on_the_zones_domain_when_it_has_one`, `InventoryRulesServiceTests.An_external_domain_belongs_to_one_zone`, `ApplicationEndpointTests.The_same_application_runs_in_three_zones_each_on_its_own_domain`
20. `ApplicationEndpointTests.The_same_application_runs_in_three_zones_each_on_its_own_domain`

## 2026-12-21, after the first review

`node scripts/check.mjs`: all checks passed. Domain 147, Application 57, Infrastructure 113, Api 72, web 109. New tests are listed in `review.md`.
