# 010: Search finds VMs by OS version

**Status**: Done. Approved by Rob on 26 December 2026.

## Goal

Searching for "Enterprise Linux 9.4", or just "9.4", finds the VMs that the list shows with that operating system. Today it finds nothing, because search reads an OS entry's vendor, name and edition but not its version.

## Domain impact

None. This is a read in the Inventory search. No new terms; the line on search in `CLAUDE.md` will say that the OS version is included.

## Acceptance criteria

1. Every word of an OS's display name, version included, finds the VMs running it: "Enterprise Linux 9.4" and "9.4" both do.
2. The version matches the way it is shown: major and minor joined by a dot, or the major version alone when there is no minor one.
3. Matching stays a case-insensitive substring, so "9" still finds 9.4, and a version with letters ("R2") matches in any case.
4. A mistyped OS version of four or more characters falls back to close ones and says so, as installed software versions do.

## Test plan

Written first, and seen to fail.

- **Infrastructure** (`SearchTests`): "9.4", a major version with no minor, and a version with letters each find the right VMs (1, 2, 3). The search vocabulary contains the joined version (1, 4).
- **API** (`SearchEndpointTests`): `?q=enterprise linux 9.4` over HTTP finds the VM with no correction reported (1), and a mistyped version reports its correction (4). This level matters because a word missing from the vocabulary can be "corrected" to something else before the database is asked.

## Changes by layer

- **Infrastructure**: `EfVirtualMachineSearch.MatchTerm` also compares the joined version. `EfSearchVocabulary.GetValuesAsync` also returns it.
- **Docs**: `CLAUDE.md`.
- Domain, Application, Api and web: none. No migration.

## Out of scope

- Application search, which doesn't cover operating systems at all.
- Ranking results or matching whole words only.

## Risks and open questions

- Short numbers find more than before: "10" will also find every VM on Windows with version 10.0. That follows the existing substring rule, and the OS filter is there for an exact choice.

Lessons applied: write the tests first (002); prove each regression test by removing the fix (009).
