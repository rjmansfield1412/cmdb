# 008: Single sign-on and roles (step 5)

## Goal

Let people sign in with their company account, and let their role decide what they can do. Keep a username-only sign-in for development, for running without single sign-on, and for when single sign-on is down.

Source: the step 5 review with Rob on 2026-12-23 (`step5-grill-summary.md` in the project's shared `cmdb/` folder). It builds on plan 007 (teams, merged) and is built before plan 012 (the Windows install).

## Lessons applied

- **An auth cookie can outlive its data** (003): a cookie is checked on each request against the user and the sign-in mode.
- **Validate return addresses with the URL parser** (004): the server now redirects too, so it applies the same rules as the web app.
- **Write the tests for a layer before its code** (002), and **prove each database safeguard on its own** (001).
- **Keep dialogs mounted, and don't close them while saving** (004, 006): this matters for signing in again on top of an open form.
- **A field copied from others needs room for all of them** (003): names from the provider can be longer than our limits.

## Decided by Rob

- OpenID Connect, with the provider set in configuration. The provider's groups decide the role.
- Three roles, below. Editors can change any record, whichever team owns it.
- Anyone who can sign in but has no CMDB group is a Reader. The role is visible in the UI.
- A sign-in lasts 4 hours by default, configurable.
- Single sign-on enabled but unavailable: username only, read-only, marked unverified. Single sign-on disabled: username only, full rights.
- No real data until single sign-on works. Password checking comes later.
- People only. An import through the UI comes next, then an API for other systems.

## Please check these

The first three are assumptions from the review that Rob hasn't confirmed. The rest are choices this plan makes.

1. **Someone running the server switches the read-only fallback on**, with a setting and a restart. It never starts by itself.
2. **Every page shows a banner while sign-in is unverified**, in the fallback and when single sign-on is disabled. Audit entries made that way are marked "unverified".
3. **People are recognised by the provider's permanent ID**, never by username. A username-only record and a single sign-on record are never joined, even if the names match.
4. **Changing the sign-in mode signs everyone out.** Otherwise someone who signed in with only a username could keep full rights after single sign-on is enabled, and an Editor could keep editing in the fallback.
5. **The mode has no default outside development.** The CMDB won't start until one is chosen, so forgetting the setting can't give everyone full rights.
6. **Signing out leaves the CMDB only**, not the person's company account. On a shared computer they need to sign out of that too, and the page says so.
7. **When a sign-in runs out, a dialog appears over the page** and signing in happens in a new tab. The page stays as it was, so typed text isn't lost.
8. **Editors also see "Add" on the Products and Teams pages.** The API can't tell adding from a form apart from adding on those pages, so hiding it would only look like a rule.

## Roles

| Can they... | Reader | Editor | Administrator |
| --- | --- | --- | --- |
| Search and view everything, including who changed what | Yes | Yes | Yes |
| Add, edit and delete VMs, their software and applications; copy applications; mark them as reviewed | No | Yes | Yes |
| Add a product or team | No | Yes | Yes |
| Edit or delete products and teams; add, edit or delete zones and operating systems | No | No | Yes |
| See sign-ins and sign-outs in the audit log | No | No | Yes |

Someone in several groups gets the highest role.

## Configuration

| Setting | Meaning |
| --- | --- |
| `SignIn:Mode` | `SingleSignOn`, `ReadOnlyFallback` or `UsernameOnly`. Development uses `UsernameOnly`. |
| `SignIn:Duration` | How long a sign-in lasts. Default `04:00:00`, from 15 minutes to 24 hours. Using the CMDB doesn't extend it. |
| `SignIn:SingleSignOn:Authority`, `ClientId`, `ClientSecret` | Which provider, and how the CMDB identifies itself to it. The secret is never in the repository. It comes from user secrets or an environment variable, and on the server from plan 012's settings file, which only administrators and the CMDB's own account may read. |
| `SignIn:SingleSignOn:RoleClaim` | The name of the claim holding the person's groups. Default `groups`. |
| `SignIn:SingleSignOn:Editors`, `Administrators` | Lists of the provider's groups that get each role. Reader needs none. |

Missing or invalid settings stop the CMDB starting, with a message naming the setting.

**If the provider is Microsoft Entra ID**, app roles are the better fit: set `RoleClaim` to `roles`. Entra sends groups as IDs rather than names, and leaves them out for people in more than 200 groups ([Microsoft's guidance](https://learn.microsoft.com/en-us/security/zero-trust/develop/configure-tokens-group-claims-app-roles)). Those people would be Readers without any obvious reason, so the CMDB logs a warning when it sees this.

## Domain impact

**Identity**
- **`Role`**: Reader, Editor or Administrator, in that order. It belongs to a sign-in, not to the stored user, because the provider decides it each time.
- **`ExternalIdentity`**: a value object holding the provider's address (issuer) and its permanent ID for the person (subject). Compared exactly, including case.
- **`User`** gains an optional `ExternalIdentity`, unique when present. Usernames stay unique ignoring case among username-only users. They aren't unique among single sign-on users, because companies reuse them.
- Each single sign-on updates the user's username and display name from the provider. Names over our limits are shortened, never refused.

**Audit**
- **`AuditEntry`** gains `IsVerified`, recorded when the entry is made. It is stored rather than worked out from the user, so that adding password checks later doesn't turn old entries into verified ones. Existing entries become unverified.

**Inventory and Catalog** don't change and still know nothing of Identity.

### Glossary changes

| Term | Meaning |
| --- | --- |
| Role | What a signed-in person may do: Reader, Editor or Administrator. |
| Sign-in mode | How people sign in: single sign-on, read-only fallback, or username only. Set at startup. |
| External identity | The identity provider's permanent ID for a person. |
| Verified | Said of a sign-in, and the audit entries made during it, when the identity provider confirmed who the person is. |

"User", "Signed-in user" and "Audit log" are updated to match.

## API impact

- `GET /api/session/options` (no sign-in needed): the sign-in mode, so the web app knows which sign-in page to show.
- `GET /api/session/sso?returnTo=`: goes to the provider. It comes back to `/api/session/sso/callback`, the address your identity team registers.
- `POST /api/session` (username) is refused with 404 in single sign-on mode.
- `GET /api/session` adds `role` and `isVerified`.
- Every endpoint that changes something requires a role. Too low a role gets 403 and a message naming the role needed.
- `audit` entries add `isVerified`. Administrators also get sign-ins and sign-outs; for others, asking for them returns none.
- `users` adds `isVerified`, so the audit log's person filter can tell two people called "rob" apart.

## Screens

- **Sign-in page:** in single sign-on mode, one "Sign in with your company account" button. In the other modes, today's form. If the provider doesn't respond or refuses, the page says so and offers Try again.
- **Header:** the person's name and role, such as "Rob, Reader".
- **Banner** on every page while sign-in is unverified. The fallback's also says that changes are off.
- **Buttons a role can't use are hidden.** Opening an address such as "New VM" without the role explains which role is needed.
- **Audit log:** an "Unverified" label on entries, and sign-ins and sign-outs for Administrators.
- **Signing in again:** see decision 7. If a different person signs in, the page reloads instead of continuing with the first person's form.

## Acceptance criteria

Signing in:

1. With single sign-on, a person signs in through the provider and lands on the page they asked for. An address outside the CMDB is ignored.
2. Someone whose username or email changes at the provider keeps the same user record. Someone given a former colleague's username gets a new one.
3. A username-only record and a single sign-on record with the same name stay separate.
4. In single sign-on mode, signing in with only a username is impossible, including by calling the API directly.
5. If the provider is unreachable, the CMDB still starts, the sign-in page explains the problem, and people already signed in carry on.
6. A tampered, expired or replayed answer from the provider is refused.
7. A sign-in ends after the configured time, even if the person has been active.
8. A cookie issued in one mode is refused in another.
9. A missing or invalid setting stops startup and names the setting. The client secret is never logged.

Roles:

10. Each role can do exactly what the table says, checked through the API for every changing endpoint.
11. A new changing endpoint without a role fails a test.
12. No matching group gives Reader. Several give the highest. Missing group information gives Reader and, for Entra's 200-group limit, a warning in the log.
13. In the fallback everyone is a Reader. In username-only mode everyone is an Administrator.

Audit and screens:

14. Entries record whether the sign-in was verified. Entries from before this change show as unverified.
15. Only Administrators see sign-ins and sign-outs, in the list and through filters.
16. The header shows the role. The banner shows in both unverified modes and not in single sign-on mode.
17. Readers see no controls for changing things. Editors see none for Administrator-only changes.
18. When a sign-in runs out while a form or dialog is open, signing in again keeps what was typed and the save then works. If a different person signs in, the page reloads.
19. New screens and dialogs have loading and error states and work with the keyboard, in light and dark.
20. The full check passes.

## Test plan

Written before each layer's code. Numbers are acceptance criteria. The API tests use a small stand-in identity provider that issues real signed tokens, so the whole sign-in is tested without an outside service.

- **Domain:** `RoleTests` (12); `ExternalIdentityTests`, `UserTests` (2, 3); `AuditEntryTests` (14).
- **Application:** `SessionServiceTests` (2, 3, 13); `AuditRecordingTests` (14); `AuditLogServiceTests` (15).
- **Infrastructure:** unique external identity, and unique usernames among username-only users, each on its own (2, 3); a migration test from the previous schema with a user and audit entries (14).
- **API:** `SingleSignOnTests` (1, 2, 5, 6, 12); `SignInModeTests` (4, 7, 8, 9, 13); `RoleTests` with every changing endpoint against every role (10); an architecture test over all endpoints (11); `AuditEndpointTests` (15).
- **Web:** `SignInPage.test.tsx` (1, 5); `AppShell.test.tsx` (16); each page as Reader and Editor (17); `SignInAgain.test.tsx` (18, 19); `AuditLogPage.test.tsx` (14, 15).
- **By hand, during Check:** all three modes in a real browser against the stand-in provider, including signing in again over an open form, with screenshots.

## Changes by layer

- **Domain:** `Identity/Role`, `Identity/ExternalIdentity`, `User`, `IUserRepository`, `Audit/AuditEntry`.
- **Application:** `ICurrentUser` gains role and verified; `SessionService`, `AuditRecorder`, `AuditLogService`, `UserService` and their models.
- **Infrastructure:** user and audit mappings, repository, audit query, one migration.
- **Api:** `Identity/SignInOptions` with startup validation, single sign-on setup, role policies on the controllers, `SessionController`, `SessionCookie`. One new package, Microsoft's own `Microsoft.AspNetCore.Authentication.OpenIdConnect`. It uses the authorization code flow with PKCE, and the CMDB doesn't keep the provider's tokens.
- **web:** session code, `SignInPage`, `AppShell`, `RequireSignIn`, a shared "can this person do this?" helper used by every page, a sign-in-again dialog, `AuditLogPage`.
- **Docs:** `CLAUDE.md`, `LESSONS.md`, and a README section on the settings, what the identity team needs to register, and how to switch the fallback on and off.

**Two pull requests:** back end first, then screens, as in step 4. Development keeps working as today in between. Single sign-on can be used once both are merged.

## Out of scope

- Checking passwords.
- Limiting Editors to their own team's records, and team membership.
- A screen for managing roles, or ending someone's sign-in early.
- Access for scripts and other systems.
- Import through the UI (the next step).

## Risks and open questions

- **Which identity provider?** Building doesn't need the answer, but before go-live someone must register the CMDB with it, create the groups and test a real sign-in for each role.
- **Going live also needs plan 012**, which is built after this one. It provides the fixed HTTPS address to register with the provider, keeps the keys that protect sign-in cookies across restarts, and handles a proxy in front. Until then, single sign-on is tested against the stand-in provider, or a real one from a developer's machine if your identity team allows it.
- **A leaver or a lost role can take up to 4 hours to take effect.** Restarting in another mode is the only way to end everyone's sign-in sooner.
- **Username-only mode gives full rights to anyone who can reach the CMDB.** The banner makes it visible but doesn't prevent it.
- **Size.** Roles touch every page that can change something. The endpoint and per-page tests are there to catch one being missed.

## Fit with plan 012 (the Windows install)

Checked on 2026-12-26. The two fit together, and nothing decided here changes. Plan 012 is built second, so it adapts in these places:

- **The installer must set the sign-in mode.** Outside development the CMDB won't start without one (decision 5), so a first install would otherwise fail.
- **The installer needs the single sign-on settings**, or must say where to add them, and must stop other accounts on the server reading the client secret.
- **Its automatic test signs in with a username**, so it must install in username-only mode.
- **Its point 7 is out of date.** Single sign-on will exist by then, so an install using it doesn't need to be limited to test data.
- **Switching the fallback on** becomes editing the settings file and restarting the `Cmdb` service. `docs/install.md` should say so.

Two things here must hold for plan 012 to work: the CMDB starts and reports healthy even when the provider is down (criterion 5), so an outage can't make an upgrade roll back; and all sign-in addresses stay under `/api`, so its web page fallback can't catch them.

## Plan changes

Made while building the back end. None changes a decision, a role or an acceptance criterion.

- **Which group gives which role** is a domain class, `RoleGroups`, and the sign-in mode is in the Application layer (`SignInMode`, `SignInSettings`), so the rule about who gets which role is in one place and tested without HTTP.
- **At least one group is required** in both `Editors` and `Administrators`. An empty list is far more likely to be a mistake than a choice, and without an Administrator nobody could add a zone.
- **`Microsoft.Bcl.Cryptography` is referenced directly**, because the version the OpenID Connect package brings has a known vulnerability (see LESSONS.md, from 013).
- **A failed sign-in** goes back to `/sign-in?error=` with `unavailable`, `refused` or `failed`, for the screens to explain.
- **The CMDB asks whether the provider is there before sending someone to it.** Its addresses are remembered for hours, so in an outage the browser would otherwise be sent to a page that never loads. Everyone shares one answer for 5 seconds, so that starting sign-ins can't flood the provider.
- **Changing the mode signs everyone out while the other mode runs.** Someone whose sign-in hasn't run out can carry on once the first mode is back. `README.md` says how to end every sign-in for good.
- **In development, the web server passes its own address on to the API**, so that single sign-on comes back to the web app's port. Found by trying it in a browser.
- **The provider answers in the address (a GET), not in a posted form**, so the two short-lived sign-in cookies can be `SameSite=Lax` instead of `None`.
- **A copy of the cookie still works after signing out, until it expires** (the follow-up from plan 013). Kept as it is: ending it would need a list of sign-ins on the server, which "ending someone's sign-in early" under Out of scope already leaves for later. It now lasts 4 hours from signing in by default, where it used to be extended for as long as it was used. Scripts can't read the cookie, and outside development it only travels over HTTPS.

## Before building

- The two bug fixes Rob put first are merged.
- The security reviewer agent noted in the `CLAUDE.md` roadmap is in place, and reviews this change.

## Status

Approved by Rob on 2026-12-26. In progress: the back end is done, the screens are next.
