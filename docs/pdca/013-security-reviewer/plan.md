# 013: A security reviewer

**Status**: Done. Rob asked for this to be in place before plan 008 (single sign-on and roles) is built. 010 to 012 are taken by other plans.

## Goal

A second, independent reviewer looks only for security problems: who can call what, sign-in, cookies, redirects, untrusted input and secrets. It runs in the Act step whenever a change could affect any of those, so plan 008 gets it without anyone having to remember.

## Lessons applied

- **Check that a safeguard is on where the work happens** (009): try the reviewer in a project thread, by giving it flaws to find.
- **Prove a regression test by removing the fix** (009): it must also approve code without the flaws, or its findings mean little.

## Domain impact

None. Only the workflow changes.

## Acceptance criteria

1. Claude Code finds a `security-reviewer` agent in a fresh clone, with nothing to install.
2. It can't use the file editing tools, and is told to leave the repository as it found it.
3. Given a change with planted flaws of the kinds plan 008 risks, it finds every one, with file, line and a way to exploit it.
4. Given the same feature without the flaws, it reports none of them.
5. The Act step says when to run it, records its review next to the other one, and treats its findings the same way. When it isn't needed, the review says why.
6. `CLAUDE.md` and `README.md` describe it, and the roadmap no longer lists it as something to add.

## Test plan

No product code changes, so there are no unit tests. By hand, in a scratch clone:

- List the agents Claude Code loads (1, 2).
- Commit a small single sign-on change with planted flaws, and run the agent on it (3). Fix the flaws and run it again (4).
- Read the skill and the documents (5, 6).
- `node scripts/check.mjs` still passes.

## Changes

- `.claude/agents/security-reviewer.md`: new.
- `.claude/skills/pdca-act/SKILL.md`: when to run it and how to record it.
- `CLAUDE.md`, `README.md`.

## Out of scope

- Fixing anything it finds in the code that is already merged. That is reported to Rob.
- The browser walk-through skill and the Microsoft Learn plugin.
- Automated scanning in CI.

## Risks

- It reads code and can miss things. It adds to the tests plan 008 requires for every endpoint and role, and doesn't replace them.
- It makes the Act step slower and more expensive for the changes that need it.
