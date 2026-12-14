using Domain.SharedKernel;

namespace Application.Features.Audit;

public interface IAuditLogReadRepository
{
    Task<PagedResult<AuditLogItem>> GetPageAsync(
        int pageNumber,
        int pageSize,
        Guid? actorId,
        string? action,
        string? entityType,
        Guid? entityId,
        bool? succeeded,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken);
}
