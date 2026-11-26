namespace PatchScope.Core;

public sealed class AuditEvent
{
    public long EventId { get; private set; }
    public DateTime TimestampUtc { get; init; }
    public string ActorIdentifier { get; init; } = "";
    public string Action { get; init; } = "";
    public string TargetType { get; init; } = "";
    public long? TargetId { get; init; }
    public string Outcome { get; init; } = "";
    public string? Reason { get; init; }
    public string CorrelationId { get; init; } = "";
    public string? ChangeDetails { get; init; }
}
