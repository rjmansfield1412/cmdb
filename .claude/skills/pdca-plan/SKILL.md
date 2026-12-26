---
name: pdca-plan
description: PDCA Plan step. Turns a change request into a written, test-first plan in docs/pdca/ and waits for approval. Use at the start of any feature, fix or refactor in this repository.
argument-hint: <what to change>
---

# PDCA: Plan

You are planning this change: **$ARGUMENTS**

Do not write production code in this step.

1. **Learn from earlier cycles.** Read `CLAUDE.md` and `docs/pdca/LESSONS.md`. Apply every lesson that is relevant and say which ones you applied.
2. **Understand the current code.** Find the aggregates, value objects, application services, repositories, endpoints and UI components this change touches. Note the existing tests that cover them.
3. **Pick an id.** Use the next free number and a short slug, for example `007-fuzzy-search`. Create the branch `pdca/<id>` from the default branch unless you are already on a `pdca/` branch or were given a branch to work on.
4. **Write `docs/pdca/<id>/plan.md`** with these sections:
   - **Goal**: one or two sentences in the user's language.
   - **Domain impact**: which bounded context and aggregates change; new or changed invariants; new domain events. Use the ubiquitous language from `CLAUDE.md` and add any new terms to its glossary.
   - **Acceptance criteria**: a numbered list a reviewer can verify one by one.
   - **Test plan**: the tests you will write first, by layer (Domain, Application, API/integration, Web). Each acceptance criterion maps to at least one test.
   - **Changes by layer**: files to add or edit in Domain, Application, Infrastructure, Api and web, in that order.
   - **Out of scope**: what you are deliberately not doing.
   - **Risks and open questions**.
   - **Status**: `Planned`.
5. **Stop and ask for approval.** Summarise the plan in a few lines and ask the user to approve or edit it. Do not continue to the Do step until they approve. If they edit it, update `plan.md`.
