# Roadmap

The planning target is 14 days. Dates are conditional on testing and release gates, especially for production operations.

- [x] Part 1 foundation — solution, explicit simulation gate, dashboard shell, idle Worker, SQLite initial migration, security documentation and tests.
- [x] Part 2 — dashboard, server registry, groups, protection workflow, CSV import, simulation permissions and audit history.
- [x] Part 3 — application catalog, manually configured targets, fixture-only inventory, scan history and CSV export.
- [ ] Part 4 proposal — design read-only readiness checks and verify outcome and coverage handling with local fixtures.
- [ ] Later — add AD discovery, readiness checks, and package intake and approval.
- [ ] Later — add controlled job handoff, manual deployment, manual and sequential batch restart, history, reports and optional SignalR status updates.
- [ ] Production readiness — validate Windows Service and internal IIS/HTTPS hosting, AD/RBAC, storage ACLs, backup and restore, and all release gates in SECURITY.md.
