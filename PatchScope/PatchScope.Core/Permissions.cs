namespace PatchScope.Core;

public enum Permission
{
    ViewServers, ManageServers, ManageServerGroups, ManageProtection, ViewAuditLogs, ImportServers,
    ScanServers, UploadPackages, ApprovePackages, DeployPackages, RestartServers, ManageSettings,
    ViewSoftwareInventory, ManageApplicationCatalog, ManageTargetVersions, ExportInventory
}

public sealed record Operator(string Identifier, IReadOnlySet<Permission> Permissions)
{
    public bool Can(Permission permission) => Permissions.Contains(permission);
}
