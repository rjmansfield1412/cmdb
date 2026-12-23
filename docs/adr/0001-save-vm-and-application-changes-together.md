# 0001: Save changes to VMs and applications together

Date: 2026-12-23. Status: accepted.

VMs and applications are separate aggregates in one bounded context, Inventory. Some changes to a VM also change applications: deleting a VM removes their placements on it, uninstalling software removes links to it, and each affected application is marked as needing review.

The usual advice is to change one aggregate per transaction and let the others follow through domain events. We don't. The use case loads the affected applications, changes them, and saves everything, with the audit entries, in one transaction.

**Why**

- It must never look as if an application still runs on a VM that is gone. With events, people would see that until the event was handled, and for ever if handling failed.
- The foreign keys from placements to VMs and software would refuse a delete that came before the application's change.
- There is one database, one process and about 500 users, so the cost of loading a few applications is small. Events would add an outbox, retries and a way to see failures.

**What follows from it**

- Splitting VMs and applications into two contexts or services later means introducing events first.
- Two people changing the same application at the same time can get a conflict (409), including when one of them only touched a VM. The person tries again.
- Each use case that removes something from a VM must remember the applications. `AffectedApplications` is the one place that does it.
