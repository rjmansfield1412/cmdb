# PDCA lessons

Lessons learned at the end of each PDCA cycle. The Plan step reads this file before planning; the Act step adds to it. Keep entries short, concrete and current: merge duplicates and delete lessons that no longer apply.

<!-- Format: - **<topic>**: <what to do differently> (from <plan id>) -->

- **Value objects with custom equality in EF Core**: when a value object's `Equals` is looser than its stored value (for example case-insensitive), give the property a strict `ValueComparer`, or EF Core will silently skip updates. Add a "change only the case and reload" test. (from 001)
- **Keep plan text in step with the code**: when the Do step renames a method or moves a folder, update `plan.md` in the same pass so the review doesn't flag drift. (from 001)
- **Prove each database safeguard on its own**: when testing that foreign keys or unique indexes block a change, save and assert each case separately; one failing statement hides the others. (from 001)
- **"Update" methods should change only what the plan says**: take the specific fields (version, path) rather than a whole details record, so identity-like fields can't change by accident. (from 001)
