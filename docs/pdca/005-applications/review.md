# 005: Review

## Round 1, 2026-12-21

```
VERDICT: REQUEST_CHANGES

FINDINGS
- [MAJOR] src/Cmdb.Infrastructure/Persistence/CmdbDbContext.cs:108 (StampEndpointScopes), with src/Cmdb.Infrastructure/Persistence/Configurations/BusinessApplicationConfiguration.cs — Two simultaneous edits of one application can both succeed and leave data that breaks the rules, because there is no concurrency token and EF writes only the columns each request changed. I proved this with a throwaway test on two contexts:
  (a) One request makes an endpoint External while another changes its URL from u1 to u2. The saved row is Url=u2, Exposure=External, ExternalUrl=u1. The CMDB-wide unique index then no longer protects u2, and it wrongly blocks u1 for everyone with a "try again" 409 that never clears. The external URL u2 also never went through the external-domain check.
  (b) One request sets a component's product to Java while another links its placement to a Redis install. Both save, which breaks decision 5.
  The window is short, but the result is silent and lasting, and unlike the foreign key races it doesn't become a 409. Fix: add a version concurrency token to the application row and bump it whenever anything in the aggregate changes, so the second save becomes the existing DbUpdateConcurrencyException 409. Making only Url and Exposure concurrency tokens fixes (a) but not (b). Add a two-context test for each case.
- [MINOR] src/Cmdb.Domain/Inventory/EndpointUrl.cs:57 — `uri.IdnHost` throws UriFormatException for hosts that Uri.TryCreate accepts but IDN rules refuse, such as `https://<zero-width joiner>.com/x` or a soft-hyphen host. POST endpoints returned 500 instead of 400. ExternalDomain.Create throws the same exception (ExternalDomain.cs:23). SearchTerms.AsStoredUrl catches only DomainException, so by reading, a VM or application search for such a URL fails too. Fix: turn UriFormatException into a DomainException in Create, and test both value objects.
- [MINOR] src/Cmdb.Application/Search/SearchTerms.cs:32 — A URL term is replaced by its stored form rather than searched as typed as well. A VM whose description contains `https://wiki/José` is no longer found by that exact text, because the term becomes `https://wiki/Jos%C3%A9` (confirmed over HTTP: 0 results). This is a regression in the existing VM search. Fix: search for both the typed term and the stored form.
- [MINOR] src/Cmdb.Domain/Inventory/EndpointUrl.cs:49 — The case of percent-escapes isn't normalised, so `https://a/x%2fy` and `https://a/x%2Fy` were both accepted in one zone although they are the same URL. This gets past decision 3. Fix: upper-case the hex digits of `%xx` in the path.
- [MINOR] src/Cmdb.Domain/Inventory/ApplicationRulesService.cs:107 — The external-domain check also runs when the URL and exposure haven't changed. After a zone gets a domain, changing only the site name or environment of an older External URL off that domain is a 400. Decision 9 says setting a domain leaves recorded URLs alone. Fix: skip the domain check when the endpoint keeps its URL and was already External, or state the current behaviour in the plan.
- [MINOR] src/Cmdb.Application/Zones/ZoneModels.cs:14 — `PUT /api/zones/{id}/external-domain` with `{}` or a misspelled property returns 200 and clears the domain (confirmed). LinkPlacementInput has the same shape, so it would drop a software link the same way. Fix: mark both properties `[JsonRequired]`, so clearing needs an explicit null.
- [NIT] src/Cmdb.Infrastructure/Search/EfSearchVocabulary.cs:49 — The VM vocabulary includes names and URLs of applications that have no VM behind them. A word found only there counts as an exact match, so it gets no typo correction and returns nothing. GetApplicationValuesAsync avoids this for products; do the same here or note it.

ACCEPTANCE CRITERIA
1. Create, read, rename, edit, delete; name unique per zone — MET (evidence: ApplicationEndpointTests.An_application_can_be_created_read_changed_and_deleted; ApplicationRulesServiceTests.Names_are_unique_within_a_zone_only)
2. Components added, edited, removed; duplicate names rejected — MET (evidence: BusinessApplicationTests.Component_names_are_unique_ignoring_case; ApplicationEndpointTests.Components_placements_and_software_links)
3. Placement in the same zone, once per VM, with matching software — MET for single requests; see MAJOR (b) (evidence: ApplicationRulesServiceTests.Components_are_placed_only_on_vms_in_the_same_zone, Linked_software_must_be_on_the_vm_and_match_the_components_product)
4. Endpoint rules — MET for the listed cases; see MAJOR (a) and the percent-escape finding (evidence: EndpointUrlTests; ApplicationRulesServiceTests.A_url_is_unique_in_its_zone_and_an_external_one_everywhere)
5. Endpoint lists only VMs in its environment — MET (evidence: ApplicationUseCaseTests.An_endpoint_lists_only_the_vms_in_its_environment)
6. Dependency rules; cycles accepted — MET (evidence: ApplicationRulesServiceTests.Dependencies_stay_in_the_zone_and_may_form_a_cycle; ApplicationEndpointTests.Dependencies_impact_and_deleting_a_vm_end_to_end)
7. Effects saved with the change that caused them — MET (evidence: ApplicationUseCaseTests, four effect tests, each asserting one save; ApplicationPersistenceTests.Losing_a_vm_its_software_or_a_dependency_saves_together_with_the_delete)
8. Same environment, or version or path change, flags nothing — MET (evidence: ApplicationUseCaseTests.Only_a_real_environment_change_flags_the_application, Uninstalling_software_flags_the_application_but_upgrading_it_does_not)
9. Review clears only the ids sent, and is audited — MET (evidence: BusinessApplicationTests.Marking_as_reviewed_clears_only_the_reasons_seen; ApplicationUseCaseTests.Marking_as_reviewed_clears_what_was_seen_and_is_recorded_once)
10. Copy lists everything left out — MET (evidence: ApplicationUseCaseTests.Copying_to_another_zone_takes_what_can_be_shared_and_lists_the_rest)
11. Impact with shortest routes and cycles — MET (evidence: ImpactCalculatorTests; ApplicationUseCaseTests.Impact_of_a_vm_lists_what_runs_on_it_then_what_depends_on_that)
12. Application search — MET (evidence: ApplicationSearchTests.Search_matches_every_application_field, Filters_sorting_and_paging)
13. VM search by application name, and by URL per environment; rows list applications — MET (evidence: ApplicationSearchTests.Vms_are_found_by_application_name_and_by_url_in_its_environment, Vm_rows_list_their_applications)
14. VM zone can't change; no Edit button — MET (evidence: VirtualMachineEndpointTests.The_zone_cannot_be_changed; VmPage.test.tsx)
15. Zones and products in use can't be deleted — MET (evidence: InventoryRulesServiceTests.Zones_and_products_used_only_by_applications_cannot_be_deleted; 409s in ApplicationEndpointTests)
16. Every change audited; a failed one writes nothing — MET (evidence: ApplicationUseCaseTests.Every_change_to_an_application_writes_one_entry_against_it, A_refused_change_saves_and_records_nothing)
17. Indexes and foreign keys refuse bad data alone; upgrade keeps data — MET (evidence: ApplicationPersistenceTests.The_database_itself_refuses and the uniqueness tests; ApplicationSearchTests.Upgrading_an_existing_database_keeps_its_vms_and_zones)
18. Architecture tests pass — MET (evidence: check.md; no framework, Identity or Audit reference in the new Inventory files)
19. External domain rules — MET (evidence: ApplicationRulesServiceTests.External_urls_must_be_on_the_zones_domain_when_it_has_one; ExternalDomainTests; ApplicationEndpointTests.The_same_application_runs_in_three_zones_each_on_its_own_domain)
20. DTA in three zones, found together — MET (evidence: ApplicationEndpointTests.The_same_application_runs_in_three_zones_each_on_its_own_domain)

NOTES
I relied on check.md and did not rerun the full suite. My probes ran in a copy under /tmp, now deleted; the working tree is untouched.
Sound on reading: route building, copy, summary and reason lengths, 404 for URL ids against 400 for body ids, no N+1 in search, and a purely additive migration.
Deleting a VM whose placement is still linked to installed software works over HTTP (204), but only the uninstall-first order is tested against a real database. Worth adding.
Missing enum values do return 400, but read "Environment '0' is not one of...". "Environment is required" would be clearer.
```

### Response

Every finding and both suggestions in the notes were fixed, each with a test that failed first (except the notes: the VM delete already worked, and the reworded message for a missing enum value has no test):

- **MAJOR:** applications have a `Version` concurrency token, raised by any change inside the aggregate (`ApplicationPersistenceTests.Of_two_simultaneous_changes_to_one_application_the_second_is_a_conflict`, four cases).
- **MINOR:** invalid hosts are a `DomainException`; URL searches use the typed and the stored form; percent-escapes are upper-cased; an unchanged External URL skips the domain check; both inputs are `[JsonRequired]`.
- **NIT:** the VM vocabulary holds only applications and URLs with a VM behind them.
- **Notes:** added `ApplicationPersistenceTests.A_vm_can_be_deleted_while_a_placement_is_linked_to_its_software`.

## Round 2

```
VERDICT: APPROVE

FINDINGS
- [NIT] CLAUDE.md (glossary, "Endpoint" and "External domain") — Two rules added after round 1 are only in the plan: percent-escapes are stored in upper case, and an External URL recorded before its zone had a domain may stay. "External URLs of the zone's applications must be on it or below it" is therefore stricter than the code. Fix: add half a sentence to each entry.

ACCEPTANCE CRITERIA
1. Create, read, rename, edit, delete; unique name per zone — MET (evidence: ApplicationEndpointTests.An_application_can_be_created_read_changed_and_deleted; ApplicationPersistenceTests.Names_are_unique_per_zone)
2. Components; duplicate names rejected — MET (evidence: BusinessApplicationTests.Component_names_are_unique_ignoring_case)
3. Placement rules, now also for simultaneous edits — MET (evidence: ApplicationRulesServiceTests.Components_are_placed_only_on_vms_in_the_same_zone; ApplicationPersistenceTests.Of_two_simultaneous_changes_to_one_application_the_second_is_a_conflict, "product and link")
4. Endpoint rules — MET (evidence: EndpointUrlTests; ApplicationPersistenceTests.Internal_urls_are_unique_per_zone, External_urls_are_unique_everywhere_and_follow_a_change_of_exposure; same simultaneous test, "url and exposure")
5. Endpoint lists only VMs in its environment — MET (evidence: ApplicationEndpointTests.Endpoint_urls_are_checked_and_list_the_vms_in_their_environment)
6. Dependency rules; cycles accepted — MET (evidence: ApplicationRulesServiceTests.Dependencies_stay_in_the_zone_and_may_form_a_cycle)
7. Effects saved with their cause — MET (evidence: ApplicationPersistenceTests.Losing_a_vm_its_software_or_a_dependency_saves_together_with_the_delete, A_vm_can_be_deleted_while_a_placement_is_linked_to_its_software)
8. Same environment, version or path change flags nothing — MET (evidence: ApplicationUseCaseTests.Only_a_real_environment_change_flags_the_application)
9. Review clears only the ids sent; audited — MET (evidence: BusinessApplicationTests.Marking_as_reviewed_clears_only_the_reasons_seen)
10. Copy lists what it left out — MET (evidence: ApplicationEndpointTests.Copying_reports_what_was_left_out)
11. Impact, shortest routes, cycles — MET (evidence: ImpactCalculatorTests)
12. Application search — MET (evidence: ApplicationSearchTests, ApplicationSearchServiceTests)
13. VM search by application name and by URL per environment — MET (evidence: ApplicationSearchTests.Vms_are_found_by_application_name_and_by_url_in_its_environment)
14. VM zone can't change — MET (evidence: VirtualMachineEndpointTests.The_zone_cannot_be_changed; VmPage.test.tsx)
15. Zones and products in use can't be deleted — MET (evidence: InventoryRulesServiceTests.Zones_and_products_used_only_by_applications_cannot_be_deleted)
16. Every change audited; a failed one writes nothing — MET (evidence: ApplicationUseCaseTests.Every_change_to_an_application_writes_one_entry_against_it, A_refused_change_saves_and_records_nothing)
17. Indexes and foreign keys refuse alone; upgrade keeps data — MET (evidence: ApplicationPersistenceTests.The_database_itself_refuses; ApplicationSearchTests.Upgrading_an_existing_database_keeps_its_vms_and_zones)
18. Architecture tests pass — MET (evidence: check.md)
19. External domain rules — MET (evidence: ApplicationRulesServiceTests.External_urls_must_be_on_the_zones_domain_when_it_has_one, An_external_url_recorded_before_the_zone_had_a_domain_may_stay)
20. DTA in three zones, found together — MET (evidence: ApplicationEndpointTests.The_same_application_runs_in_three_zones_each_on_its_own_domain)

NOTES
All seven round 1 findings are fixed. I relied on check.md for the full suite; my probes ran in a /tmp copy, now deleted.
Version token: VM deletes across two applications, component and placement removal, repeated saves, and deleting an application in a dependency cycle all raise versions correctly. A concurrent edit gives a conflict and saves nothing.
URLs: about 50 odd inputs gave no exception other than DomainException, and every stored form reads back unchanged, so rows can't fail to load.
Expected side effect: deleting a VM can now return 409 if someone edits any application on it at the same moment. Plan 006 should offer a retry there.
```

### Response

The NIT is fixed in CLAUDE.md.

### Follow-ups

- Plan 006: when deleting a VM returns a 409 because an application on it changed at the same moment, offer a retry.
