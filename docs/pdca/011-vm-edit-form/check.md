# Check

## 26 December 2026

`node scripts/check.mjs` passed: Domain 161, Application 62, Infrastructure 128, Api 81, Web 199 (631 in all, 14 of them new). No new warnings. Plans 010 and 011 were built and checked together.

The new tests were seen to fail before the change, and the ones about dialogs again with only `FocusManager` taken out. Criterion 1: "closes an open form…" in `VmPage.test.tsx`. Criteria 2 and 3: "closes the … dialog and leaves the page readable" there, and "Leaving through the browser history with a dialog open" in `ApplicationPage.test.tsx`.

By hand in Chromium against the running app: Back and Forward with an open form (VM and application) and an open dialog (Delete VM, Add software, Delete application, Copy to another zone), and from a dialog to the VM list. The form or dialog closed each time, and the page was visible to screen readers again within a second. Without `FocusManager` it stayed hidden.
