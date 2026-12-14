namespace Application.Features.Audit;

public sealed record AuditLogItem(
    long Id,
    Guid ActorId,
    string Action,
    string EntityType,
    Guid EntityId,
    string? IpAddress,
    bool Succeeded,
    string? FailureReason,
    DateTime OccurredAt);
