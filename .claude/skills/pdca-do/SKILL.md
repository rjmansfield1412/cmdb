---
name: pdca-do
description: PDCA Do step. Implements the approved plan in docs/pdca/, tests first, respecting the DDD layering rules. Use after a plan has been approved.
argument-hint: "[plan id, defaults to the newest]"
---

# PDCA: Do

1. **Load the plan.** Use `docs/pdca/$ARGUMENTS/plan.md`, or the newest plan whose status is `Planned` or `In progress` if no id was given. If it is not approved, stop and run the Plan step instead. Set its status to `In progress`.
2. **Write the tests first**, layer by layer, following the plan's test plan. Run just those tests and confirm they fail for the right reason.
3. **Implement inside-out**: Domain, then Application, then Infrastructure, then Api, then web. Follow every rule in `CLAUDE.md`, in particular:
   - The domain has no dependency on EF Core, ASP.NET or any other framework.
   - Aggregates protect their own invariants; no public setters on domain state.
   - Persistence goes through repository interfaces declared in Application or Domain and implemented in Infrastructure.
4. **Run the relevant tests often** with `dotnet test --filter` or `npm test -- <pattern>` while you work. Run only what you changed until it passes.
5. **Keep to the plan.** If you discover the plan is wrong or incomplete, update `plan.md` with a short "Plan changes" note explaining why. If the change is large, stop and ask the user.
6. **Do not commit.** Committing happens after the Check and Act steps. When the implementation is complete, continue with the Check step.
