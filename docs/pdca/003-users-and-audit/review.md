# 003: Review

Reviewer: `pdca:reviewer` agent, 2026-12-21, on the uncommitted change on top of plan 002 (`git diff HEAD`).

## First review

The first review approved, with MINOR and NIT findings. Its full text was not kept, so this is a summary of what it found and what changed.

| Finding | Response |
| --- | --- |
| MINOR: `to=9999-12-31` overflowed when the audit query added a day for the upper bound | Fixed: the last possible date is no upper bound at all. Test `The_last_possible_date_is_a_valid_upper_bound`. |
| MINOR: a cookie for a user who no longer exists (for example after the database was reset) reached the use cases and gave a misleading 409 | Fixed: the cookie's `OnValidatePrincipal` rejects the principal and signs it out, so the request is a 401. Test `A_cookie_for_a_user_who_no_longer_exists_is_signed_out`. |
| MINOR: the cookie's Secure flag followed the request, so a proxy that ends TLS would let it travel over plain HTTP | Fixed: Secure is Always outside Development. |
| NIT: product versions in a search row sort as text, so "7.10" comes before "7.2" | Left as a follow-up (below). |
| NIT: two simultaneous first sign-ins with the same new username give one of them a 409 | Left as a follow-up (below). |

## Second review

```
VERDICT: REQUEST_CHANGES

FINDINGS
- [MAJOR] src/Cmdb.Domain/Audit/AuditEntry.cs:42 (used at :85), src/Cmdb.Application/VirtualMachines/VirtualMachineService.cs:156, src/Cmdb.Application/Catalog/OsCatalogService.cs:63: `ItemNameMaxLength = 200` is shorter than item names the domain already accepts. An OS display name can be up to 317 characters (Name 150 + Edition 100 + "Major.Minor" 65, plus the spaces). A software label "Product Version" can be up to 265 (product name 200 + version 64). `AuditEntry.Record` runs `Guard.Required(itemName, 200, …)`, which throws `DomainException`. So creating, editing or deleting such an OS entry, or installing, updating or uninstalling such software, now fails with a 400 "Audit item name must be at most 200 characters". These inputs were valid under 002, so this is a regression, and AC5 ("every successful create… writes exactly one entry") does not hold at the limits. Fix: raise `ItemNameMaxLength` to at least 320 (or derive it from the source limits) and regenerate the not-yet-merged migration. Add a test that records the longest valid OS entry and the longest valid software install. The summaries ("Installed "/"Uninstalled " + label, at most 277) fit in 300 today, but the same test should cover them.
- [NIT] src/Cmdb.Api/Controllers/SessionController.cs:42: now that `OnValidatePrincipal` rejects cookies for unknown users, the `user is null` branch in `Get` can no longer run. Remove it, or keep it with a comment that it is a backstop.
- [NIT] tests/Cmdb.Api.Tests/AuditEndpointTests.cs:91: `today` is read after the zones are created. If the run crosses midnight UTC, `from=today&to=today` misses the entries and the test fails. Read the date before the creates, or use from=yesterday and to=tomorrow.

ACCEPTANCE CRITERIA
1. New username creates user and SignedIn entry; other case reuses the user — MET (Signing_in_again_in_another_case_is_the_same_user_and_each_sign_in_is_recorded; First_sign_in_creates_the_user_and_records_it)
2. Password property gives 400; nothing stored or logged — MET (A_password_in_the_sign_in_request_is_rejected; SessionController.cs:16 JsonUnmappedMemberHandling.Disallow)
3. 401 without the cookie except health and sign-in; existing API works with it — MET (Without_signing_in_the_api_answers_401, Health_needs_no_sign_in; 002 tests sign in through ApiClient)
4. Sign-out records SignedOut and clears the cookie; next request 401 — MET (Sign_out_is_recorded_and_ends_the_session)
5. Every successful change writes exactly one correct entry in the same save — NOT MET at the length limits (see MAJOR); otherwise met (Vm_and_software_changes_carry_the_vm_id, Zone_changes_are_recorded, Catalogue_changes_are_recorded_with_display_names, Each_change_is_in_the_audit_log_with_who_made_it)
6. Failed change (400/404/409) writes no entry — MET (A_failed_change_leaves_no_entry, API and Application)
7. Deleted VM still in the log with name, who and when — MET (Vm_history_shows_its_own_and_its_software_changes_and_survives_deletion_in_the_log)
8. Audit filters, paging, sign-ins excluded — MET (Filter_by_*, Filters_combine, Excluded_actions_are_left_out, Sign_ins_are_not_listed, Date_filters_and_paging_work_over_http, The_last_possible_date_is_a_valid_upper_bound)
9. VM history with software entries, newest first — MET (Vm_history_includes_its_software_entries_only; API history test)
10. versionsOf lists (empty or several); more than 10 is a 400 — MET (Rows_carry_every_installed_version_of_each_requested_product, Several_versions_of_one_product_share_a_cell, Versions_of_chosen_products_pass_through_and_are_capped_at_ten, Search_rows_carry_versions_of_chosen_products)
11. Same product name with a different vendor gives 409, from the rules service and the index — MET (Products_with_the_same_name_from_different_vendors_are_a_409, Database_rejects_two_products_with_the_same_name_from_different_vendors, CatalogRulesServiceTests; migration tested in ProductKeyMigrationTests)
12. Usernames unique ignoring case, accents included, by rules and index — MET (User_round_trips_and_is_found_by_username_ignoring_case_and_accents, Database_rejects_a_second_user_with_the_same_name_in_another_case with "josé"/"JOSÉ")
13. Architecture tests — MET (Inventory_and_catalog_do_not_depend_on_identity_or_audit plus the existing no-framework test)

NOTES
The three earlier fixes are confirmed. EfAuditLogQuery.cs:47 skips the upper bound for DateOnly.MaxValue, with a test. SessionCookie.cs:39/47-57 rejects the principal and signs out an unknown user, tested by A_cookie_for_a_user_who_no_longer_exists_is_signed_out. SessionCookie.cs:30 sets SecurePolicy to Always outside Development.
OnValidatePrincipal now reads the database once for every authenticated request. That is fine for about 500 users, but a short-lived cache or a SecurityStamp check could replace it when SSO arrives.
DateTimeOffsetToBinaryConverter sorts correctly only because `At` is always UTC (AuditEntry.cs:80). Keep that invariant if more DateTimeOffset columns are added on SQLite.
The two deferred NITs (version text sort, the sign-in race returning 409) are still reasonable as follow-ups. Apart from the length limit, the layering, append-only design and tests are solid.
```

## Response

| Finding | Response |
| --- | --- |
| MAJOR: audit item name limit shorter than names the domain accepts | Fixed: item name up to 400 characters, summary up to 500, in the domain and the (unmerged) migration. Test `The_longest_valid_names_can_be_recorded` creates, edits and deletes an OS entry and installs, updates and uninstalls software with every source field at its limit; it failed with the old limit. `dotnet ef migrations has-pending-model-changes` reports none. |
| NIT: unreachable branch in `SessionController.Get` | Kept, with a comment that it is a backstop for a user deleted between the cookie check and the read. |
| NIT: audit date test could fail across midnight UTC | Fixed: the test filters from yesterday to tomorrow. |

## Follow-ups

- Sort the versions in a search row's product cell by version, not text ("7.2" before "7.10"). Natural place: plan 004, where the cell is shown.
- Two first sign-ins at the same moment with the same new username: one gets a 409. Retry the lookup once on conflict, or accept it until SSO replaces sign-in (step 5).
- When SSO arrives, replace the per-request user lookup in `OnValidatePrincipal` with a cache or a security stamp.
