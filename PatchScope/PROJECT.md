# PatchScope product scope

PatchScope is an operator-driven Windows Server patch management application for critical internal servers. Development is on macOS with VS Code and .NET 10. Windows Server is the eventual runtime and target platform. The initial delivery target is 14 days, subject to the release gates in SECURITY.md.

| Area | Intended capabilities |
| --- | --- |
| Dashboard | Fleet status, protected servers, pending reboots, disk and service alerts, deployment outcomes |
| Server management | Manual registration, CSV import, AD discovery, groups and Protected Servers |
| Software inventory | Java, Chrome, Edge and custom application detection, including multiple installed versions |
| Package repository | Manual EXE/MSI upload, integrity and signature verification, provenance approval, malware scanning and validated installation behavior |
| Deployments | Explicitly approved manual deployment and deployment history |
| Readiness | Service health, disk space, pending reboot, active user session and running process checks |
| Restart management | Approved manual restart and explicitly initiated sequential batch restart |
| Governance | Audit logs, reports, RBAC and AD integration |
| Hosting | Separate Windows Worker Service installation, internal IIS/HTTPS for Web and future SignalR status updates |

Part 1 delivers the local simulation shell, architecture and security documentation, an initial SQLite migration, an inactive Worker and foundation tests. Part 2 adds the local dashboard, manual registry, CSV import, groups, protected-server workflow, permission foundation and local audit history. Part 3 adds a configurable application catalog, fixture-only manual inventory, target comparison, history and CSV export. Target operations and production hosting remain future scope.
