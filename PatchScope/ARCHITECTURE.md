# Architecture

| Project | Responsibility |
| --- | --- |
| PatchScope.Core | Server and group models, explicit operation inputs, permissions, validation and protected-by-default policy. No project or framework service dependencies. |
| PatchScope.Infrastructure | SQLite persistence, EF Core migrations, audited registry operations, CSV validation and runtime storage path checks. Depends on Core. |
| PatchScope.Web | Razor Pages composition root, loopback identity, server-management pages, dashboard and CSV preview state. Depends on Core and Infrastructure. |
| PatchScope.Worker | Independent generic host and idle hosted service. Depends on Core. |
| PatchScope.Tests | xUnit tests against Core policies and Infrastructure persistence. |

The two hosts start only with Development and explicit Simulation. Web owns SQLite initialization and derives registry counts and activity from it. Unavailable operational metrics are identified as such. Worker has no queue, persistence or target integration. The shared policy rejects protected or missing servers and denies all real operations in simulation.

## Trust boundaries

- **Browser to Web.** Local loopback and host checks restrict the simulation shell. Future production Web requires internal IIS/HTTPS, enterprise authentication, RBAC, anti-forgery and server-side validation.
- **Web to storage.** Web initializes the development database and serves files only from its web root. Production must provision service-owned ACLs for a separate runtime root such as `C:\ProgramData\PatchScope`. Keep Data, Packages, Logs and Backups outside deployed content and give each identity only its required access. Use ACLs to prevent untrusted local writers and link replacement.
- **Web to Worker.** Future Web submits typed requests and records authorization and approvals. Worker uses its own Windows Service identity and independently reads protection state, approval and mandatory pre-checks before acting. Define the job handoff and transactional claim strategy before enabling it.
- **Worker to Windows targets.** Future Infrastructure adapters implement narrow interfaces for approved operations using authenticated, encrypted WinRM with certificate validation. Choose constrained target permissions and verify them on representative nonproduction targets. Web has no target-operation credentials.

SQLite is the initial persistence choice. Define serialized production migrations, tested backup and restore, and concurrency handling before live use. Serilog writes to the console in Part 1. Production audit retention, protected log storage and operational telemetry require a separate design.

## Registry workflow

- The simulation Web host only recognizes its startup-configured identity and permissions on IPv4 loopback. Razor policy enforcement guards page access and operation services recheck mutation permissions. Registry permissions do not convey target-operation rights.
- Mutations use explicit forms and application commands. A normalized unique management address, restrictive group foreign key and application-managed concurrency version protect persistence. Concurrent updates return a reload instruction. Archived records remain in SQLite, keep their address reserved and count toward group membership.
- Server and group mutations commit with their audit events. When a generated ID is needed, the first save and audit save share an explicit transaction. CSV import uses the same transaction boundary for every accepted row and its audit records.
- CSV previews are bounded process memory. The opaque token is single-use and tied to the configured identity and a protected browser cookie. The server repeats validation and database checks on confirmation.
- The Part 2 migration rebuilds the initial SQLite Servers table and preserves existing IDs, names and protection. Legacy timestamps and management addresses are shown as unavailable until data is supplied. Review a backup and restore it to roll back this migration.

## Software inventory

The provider interface and version comparison rules live in Core. Infrastructure contains the SQLite catalog, append-only scan results, the deterministic simulation provider and bounded read/export queries. Web authorizes catalog, target, scan and export operations separately. The idle Worker has no inventory provider.

The simulation provider receives a catalog definition and numeric server identifier. The identifier maps to a fixed scenario, and labels for fixture installations come from the configured rules. The provider does not inspect the host, resolve a target address or execute a command. Executable-version rules can be saved as typed metadata and yield incomplete simulation coverage. There is no interface for user-supplied executable paths.

One scan holds the in-process scan slot and accepts at most 25 distinct, enabled, unarchived servers. Scan targets, versions, provenance and mandatory audit events commit together. The synchronous fixture run exposes completed, partially completed and failed records in history. Pending, running and cancelled are modeled for future workflows. The scan does not update registry connectivity or protection.

Inventory separates the latest attempt from the last successful configured detection. Version assessments use the current configured targets. Numeric versions compare integer components. Browser versions require four components. Java supports legacy update notation through track 8 and numeric modern versions with an optional numeric build suffix. Vendor, product and Java release track must match the configured target. Early-access qualifiers, vendor suffixes and other formats remain unsupported.

## Future Windows collection

An authenticated internal Worker would need a narrowly scoped read-only provider, allowlisted operation inputs, least-privilege target access, encrypted WinRM with certificate validation, explicit coverage reporting and predictable timeouts. Validate its authorization, credentials, telemetry, and isolation in a representative nonproduction environment before enabling it. Installations scoped to a user, portable applications, bundled runtimes, multiple Java vendors, multiple registry views and architectures, missing or malformed versions, and products absent from uninstall keys can all limit coverage. Configured-rule coverage does not imply a complete software census.
