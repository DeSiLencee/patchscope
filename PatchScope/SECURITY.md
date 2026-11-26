# Security

Assets include server availability, approved package contents, authorization decisions, target identities, inventory data and audit evidence. Threats include operator mistakes, compromised Web or Worker identities, tampered packages, malicious browser requests and hostile files or target responses.

| Threat | Required control before enabling the affected feature |
| --- | --- |
| Unauthorized operations or protected-server targeting | Server-side RBAC and explicit approvals. Default protected in the model and persistence. Independently re-read protection, authorization, approval and pre-checks at execution. A failed or unknown mandatory check blocks work. |
| Malicious package or changed installer | Separate upload, approval and execution. Stage outside wwwroot with restricted ACLs, limit and validate uploads, canonicalize paths and reject traversal or links. Verify cryptographic integrity, trusted publisher or explicitly approved provenance, malware scan and tested installation behavior. Revalidate approved bytes just before use. |
| Untrusted inputs or browser requests | Use parameterized SQL, Razor encoding, anti-forgery on mutations, strict input schemas and generic client errors. Never concatenate untrusted input into PowerShell or expose arbitrary command or unrestricted remote execution endpoints. |
| Credential theft or lateral movement | Separate least-privilege process identities. Prohibit Domain Admin, plaintext credentials and hardcoded secrets. Use internal encrypted WinRM with certificate validation and constrained target rights. Prohibit wildcard TrustedHosts, public internet exposure and third-party target agents. |
| Sensitive data and audit tampering | Sanitize logs and errors. Restrict storage and audit access, record attributable tamper-resistant events, and test backup and restore. |

## Release gates

- Both hosts reject production startup. Before enabling it, verify Windows hosting, internal HTTPS and certificates, separate least-privilege identities, authentication, role enforcement, restricted storage, and required configuration. Missing, invalid or unverifiable production controls must fail closed. Simulation is never an operational fallback.
- Preserve Windows firewall and WinRM settings. Never disable Defender, antivirus, certificate validation, UAC or other controls. Never automate updates, restarts, process termination or service termination. A future sequential batch restart requires an explicit operator request and revalidated checks for each server.
- Test boundary failures, approvals, pre-check failures and unknowns, concurrent work claims, recoverability, audit coverage and package integrity in a representative nonproduction environment before production release.
- Executable deployment is highly privileged. Installer behavior cannot guarantee zero interruption or zero restart risk. Require validated packages, approved maintenance procedures, recovery plans and operator sign-off before targeting production.

## Part 2 controls and limits

- Local simulation uses an explicit startup identity and permission allowlist. The identity represents the trusted local operating-system user boundary. Any process able to access loopback can use the configured permissions. Keep the listener private and do not forward it through a proxy. The local identity is unsuitable for production or shared environments.
- Mutation endpoints require POST and Razor antiforgery validation. Management addresses are canonicalized as ASCII DNS names or IP addresses without resolution. Separate protection commands require a reason and explicit confirmation for removal. Group membership grants no operational permission.
- CSV input is limited to 1 MiB and 1,000 data rows. UTF-8, quoting, exact header order and field lengths are validated. File input and previews use bounded transient memory. The downloadable template is fixed fictional text with no user-controlled spreadsheet cells.
- Audit events record fixed action and outcome values, the configured actor, a generated request correlation ID, field names and normalized operator-supplied protection reasons. Do not enter secrets in reason fields. The UI exposes read-only audit history. A mandatory audit failure rolls back the associated mutation.
- SQLite audit records are not tamper-proof against privileged host administrators. Production requires forwarding to external protected audit storage with restricted retention and independent access controls.

## Part 3 controls and limits

- The catalog permits only typed detection sources, literal names and publishers, and bounded product identifiers. There are no script, command, registry-write or file-path inputs. Simulation stamps provenance server-side and cannot execute Windows operations.
- Disabled or archived servers are rejected. Protected servers may participate in read-only simulation and remain protected. The server rechecks scan permissions, application state and the full server selection before recording results.
- Export requires both inventory view and export permissions and an antiforgery-protected POST. CSV cells are quoted and formula-like prefixes are neutralized. Export is bounded and must write its audit event before the file is returned.
- Run NuGet audit with direct and transitive dependencies before any production release. Missing advisory data or an unresolved relevant advisory blocks release. This check covers NuGet's published advisories at the time of the run.
