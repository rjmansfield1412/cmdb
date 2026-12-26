# CMDB

A Configuration Management Database for tracking virtual machines and the software installed on each one (a software bill of materials, including middleware such as IIS).

- **Back end:** C# / .NET 10 Web API, domain-driven design, EF Core with SQLite first and other databases pluggable later.
- **Front end:** React + TypeScript (Vite).
- **Workflow:** "Plan, Do, Check, Act" skills for Claude Code that plan, implement, test and review every change.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 22+](https://nodejs.org/)
- [Claude Code](https://code.claude.com) for the PDCA workflow

## Run it locally

```bash
# API on http://localhost:5080
dotnet run --project src/Cmdb.Api

# The OpenAPI document is at http://localhost:5080/openapi/v1.json in Development

# Web UI on http://localhost:5173 (proxies /api to the API)
cd web
npm install
npm run dev
```

Open http://localhost:5173 and sign in with any username. Passwords are not checked yet, and the password you type is never sent. The VM list is the first screen; the menu leads to applications, zones, operating systems, products, teams and the audit log.

## Signing in

`SignIn:Mode` decides how people sign in. It has no default outside development: the CMDB won't start until one is chosen. Changing it needs a restart, and a sign-in made in one mode is refused in the others.

| Mode | How people sign in | What they can do |
| --- | --- | --- |
| `SingleSignOn` | With their company account, through OpenID Connect. | Their role decides: Reader, Editor or Administrator. |
| `ReadOnlyFallback` | With only a username. For when single sign-on is down. | Look, but change nothing. |
| `UsernameOnly` | With only a username. Used in development. | Everything. Anyone who can reach the CMDB has full rights, so don't use it with real data. |

### Settings

Set these in `appsettings.json`, or as environment variables with two underscores for each colon (`SignIn__Mode`). Number the entries of a list from 0 (`SignIn__SingleSignOn__Editors__0`, `SignIn__SingleSignOn__Editors__1`).

| Setting | Meaning |
| --- | --- |
| `SignIn:Mode` | One of the modes above. Required. |
| `SignIn:Duration` | How long a sign-in lasts, from `00:15:00` to `24:00:00`. Default `04:00:00`. Using the CMDB doesn't extend it. |
| `SignIn:SingleSignOn:Authority` | The identity provider's address, starting with `https://`. |
| `SignIn:SingleSignOn:ClientId` | The CMDB's ID at the provider. |
| `SignIn:SingleSignOn:ClientSecret` | The CMDB's secret at the provider. **Never put it in the repository.** |
| `SignIn:SingleSignOn:RoleClaim` | The claim that lists a person's groups. Default `groups`. |
| `SignIn:SingleSignOn:Editors` | The provider's groups that make someone an Editor. |
| `SignIn:SingleSignOn:Administrators` | The provider's groups that make someone an Administrator. |

The single sign-on settings are required in `SingleSignOn` mode and ignored in the others. A missing or invalid setting stops the CMDB starting, and the message names it. Group names must match exactly, including case. Someone in no listed group is a Reader, and someone in several gets the highest role.

On a developer's machine, keep the secret in user secrets:

```bash
dotnet user-secrets --project src/Cmdb.Api set "SignIn:SingleSignOn:ClientSecret" "<the secret>"
```

### What the identity team needs to register

- A confidential web application using the authorization code flow with PKCE.
- The redirect address `https://<the CMDB's address>/api/session/sso/callback`.
- The scopes `openid` and `profile`.
- The person's groups, sent in the ID token. List only the groups the CMDB uses if the provider allows it.

With **Microsoft Entra ID**, use app roles and set `RoleClaim` to `roles`. Entra sends groups as IDs rather than names, and leaves them out for people in more than 200 groups. Those people would be Readers, and the CMDB logs a warning when it happens.

### When single sign-on is down

1. Set `SignIn:Mode` to `ReadOnlyFallback` and restart the CMDB. The other settings can stay.
2. When single sign-on works again, set it back to `SingleSignOn` and restart.

People who were already signed in when the provider went down can carry on without this, until their sign-in runs out. Restarting in another mode signs them out, but switching back lets them carry on if their sign-in hasn't run out.

To end every sign-in for good, for example because someone's access must stop now, stop the CMDB, delete the keys that protect its cookies, and start it again. ASP.NET Core keeps them in the profile of the account that runs the CMDB, by default in `%LOCALAPPDATA%\ASP.NET\DataProtection-Keys` on Windows and `~/.aspnet/DataProtection-Keys` on Linux.

## Check everything

```bash
node scripts/check.mjs
```

This builds the solution, runs all .NET tests, then lints, tests and builds the web app. CI runs exactly the same script.

## Repository layout

```
src/
  Cmdb.Domain/          Aggregates, value objects, domain rules (no framework references)
  Cmdb.Application/     Use cases, DTOs, ports
  Cmdb.Infrastructure/  EF Core, repositories, database provider selection
  Cmdb.Api/             ASP.NET Core host and HTTP endpoints
tests/                  xUnit tests per layer, including architecture tests
web/                    React + TypeScript front end
.claude/                Claude Code PDCA skills and reviewer agents
.githooks/              The commit gate
docs/adr/               Architecture decisions and why they were made
docs/pdca/              One folder per change: plan, check results and review; LESSONS.md
scripts/                check.mjs (the green/red gate) and helpers
```

## The PDCA workflow

The skills and the reviewer agents are in `.claude/`, so Claude Code loads them with the repository, in claude.ai project threads too. There is nothing to install. If you installed the earlier plugin, remove it with `/plugin uninstall pdca@cmdb-tools`.

For each change:

| Step | Command | What happens |
| --- | --- | --- |
| Plan | `/pdca-plan add fuzzy search` | Reads `CLAUDE.md` and past lessons, writes `docs/pdca/<id>/plan.md` with acceptance criteria and a test plan, and waits for your approval. |
| Do | `/pdca-do` | Writes the tests first, then implements inside-out (Domain, Application, Infrastructure, Api, web). |
| Check | `/pdca-check` | Runs `node scripts/check.mjs` and fixes failures until everything is green. |
| Act | `/pdca-act` | The `pdca-reviewer` agent reviews the diff against the plan and the DDD rules. The `security-reviewer` agent also reviews changes to the API, sign-in, input handling, settings and the like. Findings are fixed, the change is committed, and lessons go into `docs/pdca/LESSONS.md`. |

`/pdca-cycle <change>` runs all four steps, pausing after the plan.

A git hook refuses commits by Claude unless what is staged is exactly what last passed `scripts/check.mjs`. Your own commits are not affected; CI checks those. Claude Code switches the hook on when a session starts on your computer. Cloud environments do it in their setup script:

```bash
git config core.hooksPath .githooks
```

See [CLAUDE.md](CLAUDE.md) for the architecture rules and ubiquitous language.
