---
name: pdca-check
description: PDCA Check step. Runs the full build, lint and test suite, records the result, and fixes failures before handing over to review. Use after implementing a planned change, or whenever asked to verify the repository is green.
argument-hint: "[plan id, defaults to the newest]"
---

# PDCA: Check

1. Run `node scripts/check.mjs` from the repository root. This is the same check CI runs: .NET build and tests, then web lint, tests and build.
2. **If it fails:** read the first failure, fix the cause (never skip, delete or weaken a test to get green), re-run only the failing tests until they pass, then re-run `node scripts/check.mjs`. After three full failed runs, stop and tell the user what still fails.
3. **When it passes:** append a dated entry to `docs/pdca/<id>/check.md` with the summary (test counts per project, anything notable such as new warnings or slow tests).
4. Verify each acceptance criterion in `plan.md` has a test that now passes. List any criterion without one and treat it as a failure: go back to the Do step.
5. Continue with the Act step.
