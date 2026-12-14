using Domain.SharedKernel;

namespace Application.Features.Audit;

public sealed record GetAuditLogsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    Guid? ActorId = null,
    string? Action = null,
    string? EntityType = null,
    Guid? EntityId = null,
    bool? Succeeded = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null)
    : IRequest<Result<PagedResult<AuditLogItem>>>;

public sealed class GetAuditLogsQueryHandler
    : IRequestHandler<GetAuditLogsQuery, Result<PagedResult<AuditLogItem>>>
{
    private readonly IAuditLogReadRepository _repository;

    public GetAuditLogsQueryHandler(IAuditLogReadRepository repository)
        => _repository = repository;

    public async Task<Result<PagedResult<AuditLogItem>>> Handle(
        GetAuditLogsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.FromUtc.HasValue && request.ToUtc.HasValue && request.FromUtc > request.ToUtc)
            return Result<PagedResult<AuditLogItem>>.Failure(
                new Error("Audit.InvalidDateRange", "The start time must be earlier than the end time."));

        var page = PaginationRequest.Create(request.PageNumber, request.PageSize);
        var result = await _repository.GetPageAsync(
            page.PageNumber,
            page.PageSize,
            request.ActorId,
            Normalize(request.Action),
            Normalize(request.EntityType),
            request.EntityId,
            request.Succeeded,
            request.FromUtc,
            request.ToUtc,
            cancellationToken);

        return Result<PagedResult<AuditLogItem>>.Success(result);
    }

    private static string? Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
