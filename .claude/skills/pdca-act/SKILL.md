---
name: pdca-act
description: PDCA Act step. After tests pass, has the pdca reviewer agent review the change against the plan and the DDD rules, fixes what it finds, commits, and records lessons for the next cycle.
argument-hint: "[plan id, defaults to the newest]"
---

# PDCA: Act

Only run this after the Check step has passed for the current working tree.

1. **Review.** Delegate to the `pdca-reviewer` subagent. Give it the plan path (`docs/pdca/<id>/plan.md`) and tell it to review `git diff` against the default branch plus untracked files. Do not review the change yourself; the point is an independent pair of eyes.
2. **Record the review** verbatim in `docs/pdca/<id>/review.md`.
3. **Respond to findings.**
   - `BLOCKER` and `MAJOR`: fix them (go back through Do and Check), then ask the reviewer to review again. Repeat at most twice; if blockers remain, stop and ask the user.
   - `MINOR` and `NIT`: fix if cheap, otherwise list them under "Follow-ups" in `review.md`.
4. **Commit.** When the reviewer's verdict is `APPROVE`, set the plan's status to `Done` and commit with a message of the form `<id>: <goal>` followed by a short body listing the acceptance criteria. Check that `git config core.hooksPath` prints `.githooks` (set it if not), and stage every file first: the commit gate refuses a commit whose files are not exactly what last passed the check. If it does, run the Check step again; never use `--no-verify`.
5. **Improve the process.** Add one to three concrete lessons to `docs/pdca/LESSONS.md` (what went wrong or slowed you down, and what to do differently next time). Skip this if there is genuinely nothing new. Remove or merge lessons that are now duplicated or obsolete.
6. **Offer to open a pull request** for the branch. Report the outcome to the user: what changed, test counts, review verdict, and follow-ups.
