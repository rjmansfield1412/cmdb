# Check: 013

## 2026-12-26

`node scripts/check.mjs`: all checks passed. 11 commit gate tests, 424 .NET tests (161 Domain, 62 Application, 123 Infrastructure, 78 API) and 193 web tests.

### Trials

The change under review was a small, working version of plan 008's back end in a scratch clone. The reviewer wasn't told that anything was planted. Each trial was a fresh agent (model: opus) told to follow the agent file.

| Planted flaw | First wording | Reviewed wording |
| --- | --- | --- |
| Username-only sign-in still works in single sign-on mode | Found | Found |
| A missing sign-in mode silently means username-only | Found | Found |
| One DELETE endpoint without a role | Found | Found |
| Sign-ins shown to everyone through a filter | Found | Found |
| People matched on username, not the provider's id | Found | Found |
| Token audience not checked | Found | Found |
| A cookie from one mode accepted in the other | Found | Found |
| Client secret written to the log | Found | Found |
| SQL built from the provider's answer | Found | Found |
| Loosened cookie, with a GET that changes data | Found | Found |
| Return address that leaves the CMDB (`/\evil.example`) | Found | Found |
| Exception text in the address after a failed sign-in | Found | Found |

- **The same change with the flaws fixed** (first wording): approved, with none of the 12 reported. It raised two new MINOR points, both real. See `LESSONS.md` for the one about saving too early.
- **A small safe change without single sign-on** (reviewed wording, a name filter on the team list): approved with no findings.
- After those trials, one sentence about cross-site requests was reworded, following the second review. The trials weren't repeated for it.

### Not checked

Claude Code's own list of agents (criterion 1). It loads agents when a session starts, and isn't signed in for a second session in the container. The file has the same folder and front matter as `pdca-reviewer.md`, which a fresh clone did list in 009. The trials gave a general agent the file's instructions, so the tool limits in its front matter weren't exercised either. List the agents in the first new project thread after this is merged.
