# Check: 009

## 2026-12-26

`node scripts/check.mjs`: all checks passed. 11 commit gate tests, 389 .NET tests (147 Domain, 57 Application, 113 Infrastructure, 72 API) and 161 web tests.

By hand:

- In a fresh clone, Claude Code listed the five `pdca-*` skills and the `pdca-reviewer` agent.
- Session start, with the repository's hook trusted, set `core.hooksPath` to `.githooks`.
- The cloud setup script installed the .NET SDK, set the hook path and installed the web packages. It also ends cleanly without the repository.
- The gate refused this change's own commit until the check had run again.
