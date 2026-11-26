# PatchScope progress

## Part 3 complete

- Added the application catalog, typed detection rules, manually scoped version targets, deterministic simulation scans, historical snapshots, dashboard and server details integration, and audited CSV export.
- Added migration `20261126140000_SoftwareInventory` for the six catalog and inventory tables. The server registry stays intact. Web initializes four built-in definitions once for an empty catalog. Restore a verified SQLite backup to roll back the migration.
- Inventory adds view, catalog, target, scan and export permissions. A scan accepts up to 25 eligible servers and uses one in-process slot. Export is limited to 500 filtered servers. The inventory table caps each registry filter scope at 2,000 servers and identifies that limit in the UI.
- Latest detection outcomes and successful snapshots are recorded separately. Current target assessments use the current catalog target values. They do not represent security findings. All inventory records in Part 3 have Simulation provenance.

### Part 3 verification

- Ran on macOS arm64 with .NET SDK 10.0.404. Restore succeeded and the final solution build reported zero warnings and zero errors. All 49 xUnit tests passed, including all 31 previous tests.
- Both local HTTP smoke tests passed. The inventory test covered built-ins, custom application creation, invalid rule input, target configuration, simulated scans, multi-version results, Not Installed versus errors, dashboard and server details, history and restart persistence, CSV export, authorization, antiforgery, unchanged protection and connectivity, and blocked production startup.
- NuGet restore ran with audit mode `all` for direct and transitive dependencies. A second check with a fresh HTTP cache ran `dotnet package list --project PatchScope.slnx --vulnerable --include-transitive --no-restore`. NuGet reported no known vulnerable packages for all five projects using nuget.org. No audit settings or warnings were suppressed in the project.

### Pending

Windows collection, health checks, packages, deployments, restarts and production hosting remain future scope. A scan uses literal fixture metadata and cannot validate real detection coverage. Production startup stays blocked. The next proposed part is read-only readiness checks using local fixtures.

## Part 2 complete

- Replaced fictional dashboard counts with local SQLite registry and activity data. Scan, deployment and Worker telemetry show their unavailable states.
- Added server registration, editing, filtering, sorting, pagination, details, disabling and archiving. Added group management, per-server protection, CSV import and read-only audit history.
- Added explicit loopback simulation identity and permissions, antiforgery and request limits, normalized address uniqueness, and optimistic concurrency. State changes and mandatory audit records commit together.
- Added `20261126130000_ServerManagement`. It preserves Part 1 IDs, names and protection while adding registry fields, groups and audit events. Legacy addresses and timestamps are left unavailable until supplied. Restore a backup to roll back.

### Part 2 verification

- macOS arm64 with .NET SDK 10.0.404 staged under `/tmp`.
- Restore succeeded using the cached NuGet source. Online vulnerability auditing was disabled for that offline run. The build had zero warnings and zero errors.
- All 31 xUnit cases passed, including the original 13. Tests cover legacy migration, authorization, protected defaults, duplicate detection, CSV validation, atomic audit rollback, concurrency and database-backed metrics.
- The loopback HTTP smoke test passed. It exercised the dashboard, registration, editing, groups, protection removal and recovery, CSV preview and import, session-bound previews, details, archiving, audit history, and persistence across restart. It also verified rejection of invalid, unauthorized and missing-antiforgery requests and denied production startup. The smoke test used fictional records, disposable SQLite storage and no proxies.

### Pending

Production startup remains blocked. The simulation identity trusts the local loopback boundary and has no production role. Worker status is unknown to Web. Software inventory, health checks, WinRM, packages, deployments, restarts, and production AD/IIS remain future work. SQLite audit history requires external protected logging before a production release.

## Part 1 complete

### Completed

- Created the Web, Core, Infrastructure, Worker and Tests projects under the .NET 10 solution.
- Added the loopback Razor Pages simulation, eight fictional metrics, eight placeholder sections and local Bootstrap assets.
- Added configurable runtime paths, an initial SQLite migration and protected defaults in Core and SQLite.
- Added the idle Worker, explicit simulation startup gates, and generic errors. Production startup is blocked in both hosts.
- Documented product scope, operational boundaries, release gates and the roadmap.

### Verification

Verified on macOS arm64 with .NET SDK 10.0.404 staged under /tmp.

- NuGet restore succeeded.
- Solution build succeeded with zero warnings and zero errors.
- xUnit passed all 13 cases, covering migration consistency and repeatability, protection defaults, mode rejection, filesystem overlap rejection and denial of real operations in simulation.
- Loopback smoke checks passed for the dashboard, all eight placeholders, local CSS, untrusted host rejection, and SQLite initialization outside the web root. Configured network listeners did not bind. Both hosts rejected unsafe startup modes before creating storage, and the idle Worker and Web shut down cleanly.
- The initial smoke run generated a user-profile data protection key through the ASP.NET Core default. The generated key was removed, Web now uses ephemeral keys, and the final smoke run passed with sanitized console output.
