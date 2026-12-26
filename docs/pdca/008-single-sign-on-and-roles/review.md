# Review: 008

Findings are shortened here.

## Part 1, the back end

### pdca-reviewer: APPROVE

Criteria 1 to 15 met for the back end, and 20 on the evidence of `check.md`. 16 to 19 are the screens.

- [MINOR] `README.md`, `CLAUDE.md`, `plan.md`: "changing the mode signs everyone out" holds only while the other mode runs. A cookie works again after switching back, until it expires. **Fixed** in the wording, with how to end every sign-in for good.
- [MINOR] `SignInOptions.cs`: group names weren't trimmed, so a stray space silently made its members Readers. **Fixed.**
- [NIT] `SingleSignOnTests.cs`: a test name claimed more about tokens in the log than it checks. **Fixed.**
- [NIT] `README.md`: didn't say how to write a list as environment variables. **Fixed.**

### security-reviewer: APPROVE

Every endpoint is as the plan says. It ran 226 tests in a copy, including its own attempts at hostile return addresses, cross-site sign-in and simultaneous first sign-ins.

- [MINOR] `SingleSignOn.cs`: every anonymous start of a sign-in made the server ask the provider, so anyone could flood it. **Fixed**: one answer is shared for 5 seconds.
- [MINOR] The migration's undo left single sign-on users with their id as the unique name, which someone could type as a username in the older version. **Fixed**, and tested.

Not checked: a real identity provider, and HTTPS behind a proxy (plan 012).

### Follow-ups

- When one person signs in for the very first time in several tabs at once, one can end with "failed" and work on the second try.
- Don't release between the two parts: until the screens are merged, single sign-on mode still shows the username form.
