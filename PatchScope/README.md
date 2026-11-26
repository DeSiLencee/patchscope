# PatchScope

An internal Windows Server patch management application. Part 3 adds a local application catalog and simulation-only software inventory to the server registry and audit tools.

## Local development

Use a .NET 10 SDK and run from the workspace.

```sh
dotnet restore PatchScope.slnx
dotnet build PatchScope.slnx --no-restore
dotnet test PatchScope.slnx --no-build
```

Run Web at [http://127.0.0.1:5080](http://127.0.0.1:5080). The configured local identity is an audit label. The permission list is explicit, and an empty list grants no access to managed pages. Do not proxy the simulation listener or share it with an untrusted local user.

```sh
DOTNET_ENVIRONMENT=Development \
PatchScope__Mode=Simulation \
PatchScope__SimulationIdentity=local-operator \
PatchScope__SimulationPermissions=ViewServers,ManageServers,ManageServerGroups,ManageProtection,ViewAuditLogs,ImportServers,ViewSoftwareInventory,ManageApplicationCatalog,ManageTargetVersions,ScanServers,ExportInventory \
dotnet run --project PatchScope.Web --no-launch-profile
```

The optional Worker runs separately and stays idle.

```sh
DOTNET_ENVIRONMENT=Development PatchScope__Mode=Simulation \
dotnet run --project PatchScope.Worker --no-launch-profile
```

Web initializes SQLite in `.patchscope/Data/patchscope.db` by default. `PatchScope__StorageRoot` selects a user-controlled, link-free path outside the web root. On macOS, use `/private/tmp` for temporary custom paths because `/tmp` is a symlink. Set `PatchScope__SeedSamples=true` to add five labeled fictional records only when the registry is empty. The default leaves the registry empty.

Use reserved addresses such as `lab-app-01.example.invalid`. Example group names include Application Servers, Database Servers, Web Servers, Infrastructure Servers and Test Servers. Create named groups before referencing them in CSV. Download the fixed template from Import Servers. Invalid and duplicate rows are excluded from the preview, and the selected valid rows are revalidated and committed together. Preview tokens expire after ten minutes or on host restart.

## Local software inventory

Choose an application at `/inventory`, select up to 25 enabled and unarchived servers, and start a manual scan. Protected servers are eligible for these read-only scans. The Application Catalog holds the Oracle JRE, JDK, Chrome and Edge definitions and supports custom definitions, literal detection rules and manually entered targets. Java targets require an explicit major release track. A version comparison is a comparison to that target only.

Results use deterministic simulation scenarios selected by server ID and literal catalog rules. Each run produces new history. A failed attempt does not replace the last successful snapshot. CSV export is limited to 500 filtered servers and requires the export permission. The results and dashboard are explicitly labeled Simulation.

Run the HTTP checks with the built Debug solution and port 5080 free. Both scripts use disposable local storage.

```sh
python3 -B PatchScope.Tests/smoke.py
python3 -B PatchScope.Tests/inventory_smoke.py
```

Both hosts reject production startup. Remote collection, Worker telemetry and deployment are future scope.

See [PROJECT.md](PROJECT.md), [ARCHITECTURE.md](ARCHITECTURE.md), [SECURITY.md](SECURITY.md), [TASKS.md](TASKS.md) and [PROGRESS.md](PROGRESS.md).
