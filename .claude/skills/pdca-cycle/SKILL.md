---
name: pdca-cycle
description: Runs a complete Plan, Do, Check, Act cycle for one change, pausing for approval after the plan. Use when the user asks to build, fix or change something in this repository and wants the full PDCA workflow.
argument-hint: <what to change>
---

# PDCA: full cycle

Run the four PDCA steps for **$ARGUMENTS**, in order, following each step's skill exactly:

1. `/pdca-plan $ARGUMENTS` and wait for the user's approval of the plan.
2. `/pdca-do`
3. `/pdca-check`, looping back to Do until it passes.
4. `/pdca-act`, looping back to Do and Check for any blocker or major finding.

Keep one change per cycle. If the request contains several independent changes, propose splitting it into several cycles in the Plan step.
