using PatchScope.Core;

namespace PatchScope.Infrastructure;

public sealed class AuditLog(PatchScopeDbContext database)
{
    public void Add(Operator actor, string correlation, string action, string target, long? id = null,
        string? reason = null, string? details = null, string outcome = "Succeeded")
    {
        database.AuditEvents.Add(new AuditEvent
        {
            TimestampUtc = DateTime.UtcNow,
            ActorIdentifier = actor.Identifier,
            Action = action,
            TargetType = target,
            TargetId = id,
            Outcome = outcome,
            Reason = reason is null ? null : string.Join(' ', reason.Split((char[]?)null,
                StringSplitOptions.RemoveEmptyEntries)),
            ChangeDetails = details,
            CorrelationId = correlation
        });
    }

    public async Task RequireAsync(Operator actor, Permission permission, string correlation)
    {
        if (actor.Can(permission))
            return;

        Add(actor, correlation, "Authorization denied", "Permission", details: permission.ToString(), outcome: "Denied");
        await database.SaveChangesAsync();
        throw new UnauthorizedAccessException();
    }
}
