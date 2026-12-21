# 002: Review

Reviewer: `pdca:reviewer` agent, 2026-12-21, on the uncommitted change after the first green check.

```
VERDICT: REQUEST_CHANGES

FINDINGS
- [MAJOR] src/Cmdb.Infrastructure/Search/EfVirtualMachineSearch.cs:108-130 (with src/Cmdb.Application/Search/FuzzyTermResolver.cs:28) — Search fails to ignore case for any letter outside ASCII. Terms are upper-cased in .NET with ToUpperInvariant. Owner, description, build and the OS and product vendor, name and edition are upper-cased in SQL with SQLite's `upper()`, which only changes ASCII letters. So a VM owned by "José Müller" can never be found by "josé" or "müller", whatever the case typed. I confirmed this against the e_sqlite3 build the project uses: `upper('José Müller')` = `JOSé MüLLER`, and `instr(..., 'JOSÉ')` = 0. Typo tolerance can't recover it either: the resolver sees an exact match in the vocabulary and won't widen the term. Machine names and versions are not affected, because they use shadow columns stamped with ToUpperInvariant. This breaks AC 7 ("ignoring case") for people's names and free-text descriptions, the fields most likely to contain accents. Fix: give the other searchable text the same kind of upper-case shadow columns stamped in StampNormalizedNames, with a migration, and match on those. Or register an invariant `upper` on the SQLite connection inside the SQLite provider class. Add a search test with a non-ASCII owner searched in lower case.
- [MINOR] src/Cmdb.Infrastructure/Search/EfVirtualMachineSearch.cs:49,141-142 — Sorting by OS orders by `o.Name` only, with the machine name breaking ties. Entries that share a name but differ in edition or version ("Red Hat Enterprise Linux" 8.10 and 9.4) come out interleaved by machine name, so the OS display-name column the UI shows looks unsorted. Fix: order by name, then edition, major version and minor version, the same keys as the catalogue order. The test seed has a single RHEL entry, so it can't catch this.
- [MINOR] src/Cmdb.Infrastructure/Search/EfVirtualMachineSearch.cs:58 — `(criteria.Page - 1) * criteria.PageSize` is unchecked int arithmetic. A huge `page` (for example 20000000 with pageSize=200) overflows to a negative offset, and SQLite treats a negative offset as 0. The response then returns page 1's rows labelled as page 20000000. Fix: put an upper bound on `page` in VirtualMachineSearchService, or compute the offset as long and return an empty page when it exceeds int.MaxValue.
- [MINOR] src/Cmdb.Infrastructure/Persistence/Sqlite/SqliteCmdbDbContext.cs:9-12 — Primary code 19 covers every SQLite constraint, including NOT NULL and CHECK. A programming error such as a missing required column would then be reported to the user as a 409 "reload and try again" instead of failing loudly. Fix: match the extended codes for unique (2067), primary key (1555) and foreign key (787) only.
- [MINOR] src/Cmdb.Infrastructure/Persistence/CmdbDbContext.cs:42 — A VM or catalogue entry deleted by another request between load and save raises DbUpdateConcurrencyException (no inner SqliteException), so the caller gets a 500. Optimistic concurrency is out of scope, but this is the delete side of the same race AC 6 covers. Consider mapping it to 404 or 409.
- [MINOR] tests/Cmdb.Api.Tests/ReferenceDataEndpointTests.cs:78 — AC 1's product list order (vendor, then name) has no test. Neither does the OS order by family, vendor and name (only numeric versions are tested). Removing the OrderBy in ProductCatalogService.cs:18 would leave every test green. Add one ordering test per list.
- [MINOR] tests/Cmdb.Infrastructure.Tests/SearchTests.cs:74-85 — No test covers the OS vendor field on its own. "MICROSOFT" would also match IIS's vendor, and "RED HAT" also matches the OS name, so dropping `o.Vendor` from MatchTerm would go unnoticed. The `MaxAlternatives` cap of 20 (a recorded plan change) is also untested.
- [NIT] src/Cmdb.Application/Search/VirtualMachineSearchService.cs:83 — The term in `corrections` is the upper-cased form ("ELASTCSEARCH"), not the word as typed as in the plan's example. Return the original term so the UI can echo the user's words.
- [NIT] src/Cmdb.Api/Program.cs:11 — `JsonStringEnumConverter` accepts integer values by default (`"type": 6`). The plan says enums travel as strings. Pass `allowIntegerValues: false`.

ACCEPTANCE CRITERIA
1–6, 8–13 — MET. 7 — NOT MET (non-ASCII text isn't matched case-insensitively).

NOTES
Layering, the domain changes (DomainConflictException, CatalogRulesService) and the thin controllers are clean. The exception handler correctly checks the conflict type before its base DomainException.
FuzzyTermResolver is correct: the OSA distance with early exit is sound, the length limits match the plan and the tests are focused.
By design, a near-miss hostname such as "web-02" is "corrected" to "WEB-01", so a search for a decommissioned host shows a different host. The UI in 003 should make the correction prominent.
The commit will also contain step 2 (HEAD is the step 2 branch, not main), as the plan's risks note.
```

(The full per-criterion evidence list is abbreviated above; the last note is out of date, as step 2 merged in PR 2 and this branch starts from main.)

## Response

| Finding | Response |
| --- | --- |
| MAJOR: accented letters not folded by SQLite `upper()` | Fixed: `SqliteFunctions` replaces `upper()` on every SQLite connection with .NET's invariant upper-casing (registered by an EF Core connection interceptor in `SqliteCmdbDbContext`). Tests: `SearchTests.Matching_ignores_case_of_accented_letters` (confirmed failing without the fix) and `VirtualMachineEndpointTests.Search_ignores_case_of_accented_letters`. |
| MINOR: OS sort only by name | Fixed: name, edition, major, minor. Test `Sorting_by_os_uses_edition_and_version_after_the_name`. |
| MINOR: page offset overflow | Fixed: `page` capped at 100,000 (400 above that). Test case added. |
| MINOR: constraint code 19 too broad | Fixed: only extended codes for primary key, unique and foreign key. |
| MINOR: delete race gives 500 | Fixed: `DbUpdateConcurrencyException` becomes a 409. Test `Deleting_something_another_request_already_deleted_is_a_conflict`. |
| MINOR: list orders untested | Fixed: `Os_list_is_sorted_by_family_then_vendor_then_name` and `Product_list_is_sorted_by_vendor_then_name`. Family order is the order `OsFamily` lists them (Windows, Linux, Unix). |
| MINOR: OS vendor and alternatives cap untested | Fixed: `A_term_can_match_the_os_vendor_alone`, `Look_alikes_are_capped`. |
| NIT: correction term upper-cased | Fixed: `corrections[].term` is the word as typed; `matches` stay upper case. |
| NIT: enums accepted as numbers | Fixed: `allowIntegerValues: false`. Test `Enum_numbers_are_rejected`. |
| Note: near-miss hostnames are "corrected" | Follow-up for plan 003: show corrections prominently ("No exact match for web-02; showing web-01"). |

Full check green after fixes (62 domain, 23 application, 52 infrastructure, 41 API, 2 web tests).

## Second review (2026-12-21)

Verdict: **APPROVE**, with one MINOR finding.

| Finding | Response |
| --- | --- |
| MINOR: search's OS sort compared major and minor versions as text (10 before 8, 8.10 before 8.4), unlike the catalogue list | Fixed: versions sort by length, then text, which is numeric order for whole numbers without provider-specific SQL. The test now covers 8.10, 9.4 and 10.0. |

The reviewer confirmed the `upper()` replacement runs on every connection the app opens, including the startup migration. Note for future tests: `SqliteTestDatabase` registers the function by hand because it opens its connection before EF Core sees it.

## Follow-ups (plan 003)

- Show search corrections prominently, because a near-miss hostname such as `web-02` is corrected to `web-01`.
- Consider caching the search vocabulary if searches get slow.
