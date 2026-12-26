# Check: 008

## 2026-12-26, part 1: the back end

`node scripts/check.mjs`: all checks passed. 11 commit gate tests, 701 .NET tests (191 Domain, 78 Application, 136 Infrastructure, 296 API) and 199 web tests.

### Acceptance criteria

| Criterion | Tests |
| --- | --- |
| 1 | `SingleSignOnTests`: `Someone_signs_in_through_the_provider...`, `A_return_address_outside_the_cmdb_is_ignored` |
| 2 | `SingleSignOnTests.Someone_renamed_keeps_their_record...`, `SessionServiceTests`, `UserTests`, `IdentityAndAuditTests` |
| 3 | `SingleSignOnTests.Username_only_and_single_sign_on_records...`, `SessionServiceTests`, `IdentityAndAuditTests` |
| 4 | `SignInModeTests.In_single_sign_on_mode_a_username_is_not_enough...` |
| 5 | `SingleSignOnTests`: the four tests about the provider being unreachable or going down. The sign-in page's explanation comes with the screens. |
| 6 | `SingleSignOnTests`: wrong claim, wrong signature, used twice, another browser, made up |
| 7 | `SignInModeTests.A_sign_in_ends_after_the_configured_time...` |
| 8 | `SignInModeTests`: `A_cookie_survives_a_restart_in_the_same_mode_but_not_in_another`, `A_cookie_without_a_mode_role_or_verification_is_refused` |
| 9 | `SignInModeTests`: `Outside_development_the_mode_must_be_chosen`, `A_missing_or_invalid_setting_stops_startup...`; `SingleSignOnTests.The_client_secret...never_logged` |
| 10, 11 | `SignIn/RoleTests` |
| 12 | Domain `RoleTests`; `SingleSignOnTests`: `Groups_decide_the_role`, `Entras_group_limit...` |
| 13 | `SignInModeTests.With_only_a_username_the_mode_decides_the_role`, `SessionServiceTests` |
| 14 | `AuditEntryTests`, `AuditRecordingTests`, `SingleSignOnMigrationTests`, `SignInModeTests.Audit_entries_and_people...`. The label comes with the screens. |
| 15 | `AuditLogServiceTests`, `SignIn/RoleTests.Only_administrators_see_sign_ins` |
| 16 to 19 | Part 2, the screens |
| 20 | The full check |

### Safeguards taken out to see a test fail

Each of these made a test fail: removing one `[RequireRole]`, not comparing the cookie's sign-in mode, letting use extend the sign-in, and leaving the provider's sign-out address on.

### In a real browser

With the API, the web server and a stand-in provider running on another site: signing in as an Editor landed on the page asked for, the strict cookie was sent afterwards, adding a zone was refused with 403, cancelling went back to the sign-in page, and so did starting while the provider was down. This found that development came back to the wrong port, now fixed in `web/vite.config.ts`.

### After the reviews

All checks passed again with the fixes: 704 .NET tests (191 Domain, 78 Application, 136 Infrastructure, 299 API), 199 web tests and 11 commit gate tests.
