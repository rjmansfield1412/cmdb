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
