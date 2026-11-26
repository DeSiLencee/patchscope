using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PatchScope.Core;

namespace PatchScope.Infrastructure;

public sealed class ServerManagementService(PatchScopeDbContext database, AuditLog audit)
{
    public async Task<long> RegisterAsync(Operator actor, string correlation, ServerRegistration input)
    {
        await audit.RequireAsync(actor, Permission.ManageServers, correlation);
        await using var transaction = await database.Database.BeginTransactionAsync();
        var server = await AddServerAsync(input);
        await SaveAsync();
        audit.Add(actor, correlation, "Server registered", "Server", server.Id);
        await SaveAsync();
        await transaction.CommitAsync();
        return server.Id;
    }

    public async Task EditAsync(Operator actor, string correlation, long id, Guid version, ServerRegistration input)
    {
        await audit.RequireAsync(actor, Permission.ManageServers, correlation);
        var server = await LoadServerAsync(id, version);
        input = await ValidateAsync(input, id);
        var groupChanged = server.GroupId != input.GroupId;
        var changedFields = new List<string>();
        if (server.Hostname != input.Hostname) changedFields.Add("Hostname");
        if (server.ManagementAddress != input.ManagementAddress) changedFields.Add("Management address");
        if (server.DisplayName != input.DisplayName) changedFields.Add("Display name");
        if (server.Environment != input.Environment) changedFields.Add("Environment");
        if (groupChanged) changedFields.Add("Group");
        if (server.Description != input.Description) changedFields.Add("Description");
        if (server.OperatingSystem != input.OperatingSystem) changedFields.Add("Operating system");
        if (server.OperatingSystemVersion != input.OperatingSystemVersion) changedFields.Add("Operating system version");
        if (server.IpAddress != input.IpAddress) changedFields.Add("IP address");

        server.Edit(input, DateTime.UtcNow);
        audit.Add(actor, correlation, "Server edited", "Server", id,
            details: changedFields.Count == 0 ? "No field values changed" : string.Join(", ", changedFields));
        if (groupChanged)
            audit.Add(actor, correlation, "Server group changed", "Server", id);
        await SaveAsync();
    }

    public async Task SetProtectionAsync(Operator actor, string correlation, long id, Guid version,
        bool protect, string? reason, bool confirmed)
    {
        await audit.RequireAsync(actor, Permission.ManageProtection, correlation);
        var server = await LoadServerAsync(id, version);
        if (server.IsProtected == protect)
            throw new ValidationFailure("Protection already has the selected state.");
        server.SetProtection(protect, reason, confirmed, DateTime.UtcNow);
        audit.Add(actor, correlation, protect ? "Protection enabled" : "Protection removed",
            "Server", id, server.ProtectionReason);
        await SaveAsync();
    }

    public async Task ChangeAvailabilityAsync(Operator actor, string correlation, long id, Guid version, bool archive)
    {
        await audit.RequireAsync(actor, Permission.ManageServers, correlation);
        var server = await LoadServerAsync(id, version);
        if (archive)
            server.Archive(DateTime.UtcNow);
        else if (server.IsEnabled)
            server.Disable(DateTime.UtcNow);
        else
            throw new ValidationFailure("This server is already disabled.");

        audit.Add(actor, correlation, archive ? "Server archived" : "Server disabled", "Server", id);
        await SaveAsync();
    }

    public async Task SaveGroupAsync(Operator actor, string correlation, long? id, Guid version,
        string? name, string? description)
    {
        await audit.RequireAsync(actor, Permission.ManageServerGroups, correlation);
        await using var transaction = await database.Database.BeginTransactionAsync();
        var now = DateTime.UtcNow;
        var group = id is null ? new ServerGroup(name, description, now) : await LoadGroupAsync(id.Value, version);
        if (id is null)
            database.Groups.Add(group);
        else
            group.Edit(name, description, now);

        if (await database.Groups.AnyAsync(other => other.Id != group.Id && other.NormalizedName == group.NormalizedName))
            throw new ValidationFailure("A group with this name already exists.");

        await SaveAsync();
        audit.Add(actor, correlation, id is null ? "Group created" : "Group modified", "Group", group.Id);
        await SaveAsync();
        await transaction.CommitAsync();
    }

    public async Task RemoveGroupAsync(Operator actor, string correlation, long id, Guid version)
    {
        await audit.RequireAsync(actor, Permission.ManageServerGroups, correlation);
        var group = await LoadGroupAsync(id, version);
        if (await database.Servers.AnyAsync(server => server.GroupId == id))
            throw new ValidationFailure("Move servers out of this group before removing it.");
        database.Groups.Remove(group);
        audit.Add(actor, correlation, "Group removed", "Group", id);
        await SaveAsync();
    }

    public async Task<int> ImportAsync(Operator actor, string correlation, IReadOnlyList<ServerRegistration> inputs)
    {
        await audit.RequireAsync(actor, Permission.ImportServers, correlation);
        if (inputs.Count is < 1 or > CsvServerImport.MaxRows)
            throw new ValidationFailure("The preview has no importable rows or has too many rows.");

        await using var transaction = await database.Database.BeginTransactionAsync();
        var addresses = new HashSet<string>(StringComparer.Ordinal);
        var servers = new List<ManagedServer>(inputs.Count);
        foreach (var input in inputs)
        {
            var server = await AddServerAsync(input);
            if (!addresses.Add(server.ManagementAddress!))
                throw new ValidationFailure("The import contains duplicate management addresses.");
            servers.Add(server);
        }

        await SaveAsync();
        foreach (var server in servers)
            audit.Add(actor, correlation, "Server registered", "Server", server.Id, details: "CSV import");
        audit.Add(actor, correlation, "CSV imported", "Import", details: $"Registered servers: {servers.Count}");
        await SaveAsync();
        await transaction.CommitAsync();
        return servers.Count;
    }

    private async Task<ManagedServer> AddServerAsync(ServerRegistration input)
    {
        var server = ManagedServer.Register(await ValidateAsync(input), DateTime.UtcNow);
        database.Servers.Add(server);
        return server;
    }

    private async Task<ServerRegistration> ValidateAsync(ServerRegistration input, long? id = null)
    {
        input = ServerRegistration.Validate(input);
        if (await database.Servers.AnyAsync(server => server.Id != id &&
                server.ManagementAddress == input.ManagementAddress))
            throw new ValidationFailure("This management address is already registered.");
        if (input.GroupId is long groupId && !await database.Groups.AnyAsync(group => group.Id == groupId))
            throw new ValidationFailure("The selected server group no longer exists.");
        return input;
    }

    private async Task<ManagedServer> LoadServerAsync(long id, Guid version)
    {
        var server = await database.Servers.SingleOrDefaultAsync(item => item.Id == id && !item.IsArchived)
            ?? throw new ValidationFailure("The active server could not be found.");
        if (server.Version != version)
            throw new ValidationFailure("The server changed. Reload the page before trying again.");
        return server;
    }

    private async Task<ServerGroup> LoadGroupAsync(long id, Guid version)
    {
        var group = await database.Groups.SingleOrDefaultAsync(item => item.Id == id)
            ?? throw new ValidationFailure("The group could not be found.");
        if (group.Version != version)
            throw new ValidationFailure("The group changed. Reload the page before trying again.");
        return group;
    }

    private async Task SaveAsync()
    {
        try
        {
            await database.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ValidationFailure("The record changed. Reload the page before trying again.");
        }
        catch (DbUpdateException error) when (error.InnerException is SqliteException
            { SqliteExtendedErrorCode: 2067 or 787 or 1811 })
        {
            throw new ValidationFailure("A duplicate, related record, or database rule blocked the change.");
        }
    }
}
