---
name: pdca-act
description: PDCA Act step. After tests pass, has independent reviewer agents check the change against the plan, the DDD rules and security, fixes what it finds, commits, and records lessons for the next cycle.
argument-hint: "[plan id, defaults to the newest]"
---

# PDCA: Act

Only run this after the Check step has passed for the current working tree.

1. **Review.** Delegate to the `pdca-reviewer` subagent. Give it the plan path (`docs/pdca/<id>/plan.md`) and tell it to review `git diff` against the default branch plus untracked files. Do not review the change yourself; the point is an independent pair of eyes.
2. **Security review.** Also delegate to the `security-reviewer` subagent, with the same plan path and scope, when the change touches any of these:
   - `src/Cmdb.Api`, or anything about users, sign-in, roles or the audit log in any layer
   - validation of, or limits on, anything a person can send, in any layer
   - sign-in, session, API client, link, redirect or raw HTML code in `web/`
   - raw SQL, files, processes, outgoing requests, or data imported from elsewhere
   - settings, packages, CI, install and deployment scripts, `scripts/`, `.githooks/`, `.claude/` or `CLAUDE.md`

   Run it when in doubt.
3. **Record each review** verbatim in `docs/pdca/<id>/review.md`, under its reviewer's name. If the security review wasn't needed, write one line saying why.
4. **Respond to findings** from either reviewer.
   - `BLOCKER` and `MAJOR`: fix them (go back through Do and Check), then have the `pdca-reviewer` review again, and the `security-reviewer` too if it found the problem or the fix touches the list in step 2. Repeat at most twice; if blockers remain, stop and ask the user.
   - `(existing)` findings that don't count towards the verdict: don't fix them in this change. List them under "Follow-ups" in `review.md` and tell the user.
   - `MINOR` and `NIT`: fix if cheap, otherwise list them under "Follow-ups" in `review.md`.
5. **Commit.** When every reviewer's verdict is `APPROVE`, set the plan's status to `Done` and commit with a message of the form `<id>: <goal>` followed by a short body listing the acceptance criteria. Check that `git config core.hooksPath` prints `.githooks` (set it if not), and stage every file first: the commit gate refuses a commit whose files are not exactly what last passed the check. If it does, run the Check step again; never use `--no-verify`.
6. **Improve the process.** Add one to three concrete lessons to `docs/pdca/LESSONS.md` (what went wrong or slowed you down, and what to do differently next time). Skip this if there is genuinely nothing new. Remove or merge lessons that are now duplicated or obsolete.
7. **Offer to open a pull request** for the branch. Report the outcome to the user: what changed, test counts, review verdicts, and follow-ups.
