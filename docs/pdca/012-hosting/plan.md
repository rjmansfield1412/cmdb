# 012: Install and run the CMDB on our own Windows server

## Goal

Install, upgrade and back up the CMDB on a Windows server we run ourselves, with one command each and written instructions. Keep the CMDB itself able to run on Linux later.

## What you would do

**Install or upgrade.** Download the release package from GitHub, copy it to the server, unzip it and run this in PowerShell as an administrator:

```powershell
.\Install-Cmdb.ps1 -HostName cmdb.example.internal -CertificateSubject cmdb.example.internal -SignInMode SingleSignOn
```

The same command installs the first time and upgrades after that. Single sign-on also needs the provider's settings, which the installer takes from a file. Later runs remember all of these. It asks no questions, so a deployment tool you already use can run it too.

**Release.** Pushing a version tag such as `v1.0.0` makes GitHub run the full check, test the installer on a real Windows machine and publish the package.

## How it runs

| Part | How it is hosted |
| --- | --- |
| Front end | Built into static files and served by the back end, from the same address. The sign-in cookie and the `/api` addresses already rely on one address. |
| Back end | A Windows service called `Cmdb`. It starts with the server, restarts after a crash and handles HTTPS itself. |
| Database | One SQLite file on the server. There is no database product to install: SQLite is inside the package, and the CMDB creates and updates the file when it starts. |

The package includes .NET, so the server needs neither .NET nor Node.js, and no internet access. A trial build came to about 50 MB zipped, before the front end.

| Folder | Contents | On upgrade |
| --- | --- | --- |
| `C:\Program Files\Cmdb\<version>` | The program | New folder; the previous version is kept |
| `C:\ProgramData\Cmdb\config` | Settings: address, certificate, backups | Kept |
| `C:\ProgramData\Cmdb\data` | The database, and the keys that protect sign-in cookies | Kept |
| `C:\ProgramData\Cmdb\backups` | Database backups | Kept |

## Decided by Rob

- The CMDB runs on our own infrastructure, not a public cloud (2026-12-26).
- Windows for now. The .NET parts must stay portable to Unix (2026-12-26).

## Please check these

1. **No containers.** You haven't said whether they are allowed, and a Windows service doesn't need them.
2. **No IIS.** A Windows service runs the same way on Linux later, and there is less to install. If your servers must publish websites through IIS, it can sit in front: see "Behind a proxy" below.
3. **One server.** SQLite is a single file that must be on that server's own disk, not a network share. Running two servers at once needs a database such as SQL Server or PostgreSQL first.
4. **Someone starts each upgrade.** GitHub can't reach into your network, and the usual way round that, a GitHub runner on your server, is unsafe while the repository is public: [GitHub advises against it](https://docs.github.com/en/actions/reference/security/secure-use), because a stranger's pull request could run code on the server.
5. **.NET security fixes arrive with a new CMDB release**, not through Windows Update, because the package includes .NET. Someone must publish a release when Microsoft issues a fix that matters.
6. **Backups run nightly at 02:00 and 14 are kept.** They are on the same server, so your normal server backup must copy the `backups` folder somewhere else.
7. **Real data only with single sign-on.** An install in username-only mode is for test data: anyone who can reach it can sign in with any name and change anything, so limit who can reach it.

## Fit with plan 008 (single sign-on and roles)

Plan 008 is built first, so this plan adapts:

- **The installer must be told the sign-in mode** on a first install, and stops with a clear message if it isn't. The CMDB won't start without one.
- **It writes the single sign-on settings** to the settings file and stops other accounts on the server reading the client secret.
- **The installer test uses username-only mode**, because it has no identity provider.
- **`docs/install.md` explains the read-only fallback**: change the mode in the settings file and restart the `Cmdb` service.
- **An identity provider outage must not undo an upgrade.** The health check has to pass while the provider is down.
- **Sign-in addresses stay under `/api`**, so the web page fallback can't catch them.

## Lessons applied

- **Check that a safeguard is on where the work happens** (009): the installer, backup and rollback are tested on a real Windows machine, including an upgrade made to fail.
- **Prove a regression test by removing the fix** (009): used for the rollback and the sign-in keys.
- **Check what happens to an auth cookie that outlives its data** (003): the keys and database are kept together, and restoring an old backup is tested with a live cookie.
- **Undo a migration in a test, with data in it** (007): a failed upgrade restores the backup instead of relying on `Down`.

## Domain impact

None. No aggregate, invariant or domain event changes. "Release package" and "Backup" are added to the README, not the domain glossary.

## What the installer does

1. Checks it is running as an administrator, the package is complete, the certificate exists with a private key and is in date, and the port is free. If anything is wrong it stops before changing the server, and says what to fix.
2. Copies the program into a folder for its version.
3. First install only: creates the folders and settings, and registers the service under its own low-privilege account. That account can write only to `data` and `backups`, and can read the certificate's private key. Opens the HTTPS port in Windows Firewall.
4. On an upgrade: stops the service and backs up the database.
5. Starts the new version and waits for it to report the right version over HTTPS.
6. If that fails: puts back the previous version and the backup, starts it, and exits with an error. One existing database change can't be undone automatically if it is interrupted, which is why the backup comes first.

People can't use the CMDB while an upgrade runs.

Also in the package:

- `Backup-Cmdb.ps1`: makes a backup now. A scheduled task runs it nightly.
- `Restore-Cmdb.ps1 -Backup <file>`: checks the file, keeps a copy of the current database, then restores.
- `Uninstall-Cmdb.ps1`: removes the program and service. Keeps data, settings and backups unless told otherwise.

## Changes to the CMDB

- **Serve the web pages** with a fallback so that a bookmarked page opens directly. An unknown `/api` address must still give a 404, not a web page. Pages need no sign-in; the API still does. Today the published back end answers 401 at its main address.
- **Run as a Windows service**, using Microsoft's `Microsoft.Extensions.Hosting.WindowsServices`, which does nothing elsewhere. Errors go to the Windows Event Log.
- **Read settings from a file outside the program folder**, so upgrades can't overwrite them.
- **Keep the sign-in keys in the data folder**, encrypted for that server on Windows. Without a fixed place they can be lost at a restart, which signs everyone out.
- **`Cmdb.Api.exe backup <file>`**: a safe copy while the CMDB runs. Copying only `cmdb.db` isn't safe, because recent changes sit in a second file beside it. In a trial run the main file held 4 KB and the second one 510 KB.
- **`/api/health` also reports the version**, and that the database can be read.
- **Behind a proxy**: a setting naming the proxy whose forwarded address and HTTPS details can be trusted. Off by default.

## Acceptance criteria

Hosting:

1. The published program serves the web pages and the API at one address. Opening `/virtual-machines/<id>` directly works, and an unknown `/api` address gives a JSON 404.
2. The API still refuses requests without a sign-in.
3. After a restart, someone signed in stays signed in.
4. Settings come from the file outside the program folder. A missing certificate or invalid setting stops startup with a message naming it.
5. Forwarded headers are ignored unless they come from the configured proxy.
6. The same code passes the full check and serves the web pages on Linux.

Installing, on a clean Windows server:

7. One command gives a working CMDB over HTTPS, without .NET or Node.js installed.
8. The service runs under its own account, which can't change the program or settings.
9. The service starts by itself after the server restarts, and after a crash.
10. A failed check before installing, including a missing sign-in mode, changes nothing on the server. Other accounts on the server can't read the client secret.

Upgrading, backing up and removing:

11. Running a newer package upgrades the CMDB and keeps data, settings and sign-ins.
12. Running the same package again changes nothing and succeeds.
13. An upgrade that fails to start ends with the previous version running and the data as it was.
14. A backup made while someone is saving is complete and can be restored. Backups older than the newest 14 are removed.
15. Restoring refuses a file that isn't a healthy CMDB database.
16. Uninstalling keeps data, settings and backups by default.

Releasing and documentation:

17. A version tag publishes the package and its checksum only if every check and installer test passes.
18. `docs/install.md` covers requirements, the sign-in settings and fallback, the certificate, installing, upgrading, backing up, restoring, renewing the certificate, removing and common problems. Every command in it is one the installer test runs, or is marked as not tested.
19. The full check passes.

## Test plan

Written before each layer's code. Numbers are acceptance criteria.

- **Domain and Application:** none, as nothing changes there.
- **Infrastructure:** `SqliteBackupTests` (14, 15), with a write under way during the backup, and a damaged file.
- **API:** `WebPagesTests` (1, 2); `SignInKeysTests`, two hosts sharing a data folder (3); `HostSettingsTests` (4); `ForwardedHeadersTests` (5); `HealthTests`.
- **Web:** no new tests; the existing ones cover the pages.
- **Installer, on GitHub's Windows machine:** `scripts/install/Test-Install.ps1` with a throwaway certificate runs install, sign in, add a VM, install again, upgrade, a deliberately broken upgrade, back up, restore and uninstall (3, 7, 8, 10 to 16). It ends the process to check that Windows restarts it (9). It can't restart the machine, so it checks that the service is set to start automatically.
- **Linux:** the existing check, plus a test that starts the published program and opens a page (6).
- **By hand, by Rob or a colleague:** follow `docs/install.md` on a real server, including a restart (7, 9, 18).

## Changes by layer

- **Domain, Application:** none.
- **Infrastructure:** backup and database health check for SQLite.
- **Api:** `Program.cs`, a `Hosting/` folder for web pages, settings, keys and proxy, the `backup` command, one new package.
- **web:** none expected.
- **Installer:** `deploy/windows/` with the four scripts, written for the Windows PowerShell 5.1 that Windows Server includes.
- **GitHub:** `.github/workflows/release.yml`, and the installer test on pull requests that touch hosting.
- **Docs:** `docs/install.md`, `README.md`, `CLAUDE.md` (stack, commands, roadmap), `docs/adr/0002` for the hosting choice, `LESSONS.md`.

**Two pull requests:** the changes to the CMDB first, then the installer, release and instructions.

## Out of scope

- A Linux installer. The program is tested on Linux, so adding one later means only new scripts.
- More than one server, and SQL Server or PostgreSQL.
- Upgrades that start by themselves.
- Monitoring and alerts beyond the health address and Event Log.
- Changes to how sign-in works. Plan 008 covers that.

## Risks and open questions

- **What we need from your side:** a server, a DNS name, and a certificate for it that your browsers trust. Which Windows Server version is it?
- **Script rules.** If your servers run only signed scripts, the installer needs signing with your company's certificate.
- **Certificate renewal.** I couldn't confirm that the CMDB picks up a renewed certificate without a restart. The instructions will say to restart the service, unless testing shows otherwise.
- **I can't run Windows here.** The installer is tested on GitHub's Windows machines, so failures there take longer to fix.
- **Overlap with plan 008.** Both change how the CMDB starts. Rob chose on 2026-12-26 to build plan 008 first, so this plan adapts to it. Update this plan against the code before building. Single sign-on can't be tried on the real server until this is built, because it needs the fixed HTTPS address.

## Status

Planned. Approved by Rob on 2026-12-26, to be built after plan 008.
