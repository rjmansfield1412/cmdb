# Review: 009

Two rounds by an independent reviewer following `.claude/agents/pdca-reviewer.md`. Findings are summarised.

## Round 1: REQUEST_CHANGES

- [MAJOR] `scripts/fingerprint.mjs`: the gate crashed when a note in `docs/pdca` was edited after staging. **Fixed**, with a test.
- [MINOR] Git doesn't run the hook for clean merges, cherry-picks and reverts. **Documented** in the plan and `CLAUDE.md`; CI covers them.
- [MINOR] `.githooks/pre-commit`: people without Node on their Git client's path had their commits refused. **Fixed**: the hook stops before Node unless Claude is committing.
- [MINOR] `workingTree` ignored the index, so ignored files added on purpose and executable bits were refused. **Fixed**, with tests.
- [NIT] The reviewer's commands didn't show staged changes. **Fixed**.

## Round 2: APPROVE

All seven criteria met.

- [MINOR] The test for an edit straight after staging passed without the fix it guards. **Fixed**: it now fixes the file time, and fails without that line.

## Follow-ups

None.
