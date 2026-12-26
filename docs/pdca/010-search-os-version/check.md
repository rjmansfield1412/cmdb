# Check

## 26 December 2026

`node scripts/check.mjs` passed: Domain 161, Application 62, Infrastructure 128, Api 81, Web 199 (631 in all, 14 of them new). No new warnings. Plans 010 and 011 were built and checked together.

The new tests were seen to fail before the change. Criteria 1 to 3: `SearchTests.An_os_version_*`, `Vocabulary_holds_every_searchable_value` and `SearchEndpointTests.Os_version_finds_the_vms_running_it`. Criterion 4: `Mistyped_os_version_finds_the_vms_and_reports_the_correction`.
