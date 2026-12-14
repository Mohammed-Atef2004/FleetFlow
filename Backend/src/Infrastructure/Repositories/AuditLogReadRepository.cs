using Application.Features.Audit;
using Domain.SharedKernel;
using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public sealed class AuditLogReadRepository : IAuditLogReadRepository
{
    private readonly AppDbContext _db;

    public AuditLogReadRepository(AppDbContext db) => _db = db;

    public async Task<PagedResult<AuditLogItem>> GetPageAsync(
        int pageNumber,
        int pageSize,
        Guid? actorId,
        string? action,
        string? entityType,
        Guid? entityId,
        bool? succeeded,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (actorId.HasValue)
            query = query.Where(log => log.ActorId == actorId.Value);
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(log => log.Action.Contains(action));
        if (!string.IsNullOrWhiteSpace(entityType))
            query = query.Where(log => log.EntityType.Contains(entityType));
        if (entityId.HasValue)
            query = query.Where(log => log.EntityId == entityId.Value);
        if (succeeded.HasValue)
            query = query.Where(log => log.Succeeded == succeeded.Value);
        if (fromUtc.HasValue)
            query = query.Where(log => log.OccurredAt >= fromUtc.Value);
        if (toUtc.HasValue)
            query = query.Where(log => log.OccurredAt <= toUtc.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(log => log.OccurredAt)
            .ThenByDescending(log => log.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(log => new AuditLogItem(
                log.Id,
                log.ActorId,
                log.Action,
                log.EntityType,
                log.EntityId,
                log.IpAddress,
                log.Succeeded,
                log.FailureReason,
                log.OccurredAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogItem>(items, pageNumber, pageSize, totalCount);
    }
}
