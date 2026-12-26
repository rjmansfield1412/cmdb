# Review: 013

Findings are shortened here. The security review of this change was done with the new agent's own instructions.

## pdca-reviewer, first review: REQUEST_CHANGES

- [MAJOR] `pdca-act/SKILL.md`: the agent doesn't count problems that were there before the change, but the skill said to fix every BLOCKER and MAJOR. Today's username-only sign-in would have stopped unrelated changes. **Fixed.**
- [MINOR] `security-reviewer.md`: plan 008's rules were written as if they hold now. **Fixed**, and tried on a change without single sign-on.
- [MINOR] `pdca-act/SKILL.md`: the list of when to run it missed input rules outside the API project. **Fixed.**
- [MINOR] `pdca-act/SKILL.md`: a fix for a security finding wasn't seen again by the `pdca-reviewer`. **Fixed.**
- [MINOR] `security-reviewer.md`: `SameSite=Strict` isn't the only defence against cross-site requests, and doesn't cover other hosts in the company's domain. **Fixed.**
- [NIT] `security-reviewer.md`: didn't say how to run the API without touching the repository. **Fixed.**

## pdca-reviewer, second review: APPROVE

All six resolved. Criterion 1 met by inspection only; 2 to 6 met, 3 and 4 on the author's trial results.

- [MINOR] `security-reviewer.md`: the new wording about cross-site requests also described safe DELETE endpoints. **Fixed.**
- [MINOR] By its own new rule, this change needs a security review. **Done**, below.

## security-reviewer: APPROVE

- [MINOR] `pdca-act/SKILL.md`: `CLAUDE.md` describes the accepted state the reviewer relies on, so a change to it should be reviewed too. **Fixed.**

Endpoints: none affected. Not checked: whether Claude Code enforces the agent's tool list or lists the agent in a fresh clone.

## Follow-ups

- In the first new project thread after merging, confirm that Claude Code lists `security-reviewer`.
- (existing, found during the trials) Signing out removes the browser's cookie, but a copy of the cookie works until it expires. MINOR. Worth a decision while plan 008 is built.
- (existing, found during the trials) The API isn't set up for a proxy that ends HTTPS. Plan 012 covers it.
