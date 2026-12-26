# 009: The PDCA workflow works in project threads

**Status**: Done. Rob asked for this on 26 December 2026, as recommendation 1 of the setup review.

## Goal

Claude follows Plan, Do, Check, Act, and can't commit unchecked work, in claude.ai project threads as well as on a computer. Until now the skills, the reviewer and the commit gate were in a plugin that threads don't load, so none of them worked there.

## Domain impact

None. Only the workflow changes.

## Acceptance criteria

1. Claude Code finds the five skills and the reviewer agent in a fresh clone, with nothing to install.
2. With the git hook on, a `git commit` by Claude is refused unless what is staged is exactly what last passed `node scripts/check.mjs`.
3. PDCA notes (`docs/pdca`) can be committed without a new check, on their own or next to a checked change.
4. People's own commits are not affected.
5. The hook is switched on by Claude Code's session start on a computer, by a cloud environment's setup script, and otherwise by an instruction in `CLAUDE.md`.
6. The check and CI run the gate's tests.
7. The security reviewer, the browser walk-through skill and the Microsoft Learn plugin are noted in the roadmap, with the reviewer due before plan 008 is built.

## Test plan

- `scripts/commit-gate.test.mjs` runs real commits in a temporary repository: criteria 2, 3 and 4.
- By hand, in a fresh clone: what Claude Code loads and whether session start sets the hook (1 and 5). Run the setup script (5).
- `node scripts/check.mjs` (6). Read the roadmap (7).

## Changes

- `plugins/pdca/skills/*` move to `.claude/skills/pdca-*`, and the reviewer to `.claude/agents/pdca-reviewer.md`. The commands become `/pdca-plan` and so on, because only plugins can have a `pdca:` prefix on skills.
- `plugins/pdca` and the `cmdb-tools` marketplace go, so there is one copy.
- The commit gate becomes `.githooks/pre-commit`, which runs `scripts/commit-gate.mjs`. `scripts/fingerprint.mjs` compares git trees, so it can look at what is staged and not only at the working tree.
- `CLAUDE.md`, `README.md` and `.claude/settings.json` follow.

## Out of scope

The two bugs and the smaller points from the same review, and the three later tools in criterion 7.

## Risks

- `git commit --no-verify` skips any git hook. The instructions forbid it, and CI still runs the full check.
- Git doesn't run this hook for a merge without conflicts, a cherry-pick or a revert. The old gate had the same gap. CI covers them.
- Threads that started before this is merged keep the old set-up.
- Plan 007 (open pull request) also edits `CLAUDE.md` and `README.md`. The edits are in different places.
