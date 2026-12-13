using Application.Features.Claims.DTOs;
using Domain.Claims;
using Domain.Claims.Enums;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Claims.Queries.GetClaimsByStatus;

public record GetClaimsByStatusQuery(
    ClaimStatus Status,
    int PageNumber = 1,
    int PageSize = 20,
    Guid? CustomerId = null)
    : IRequest<Result<PagedResult<ClaimSummaryDto>>>;

public sealed class GetClaimsByStatusQueryHandler
    : IRequestHandler<GetClaimsByStatusQuery, Result<PagedResult<ClaimSummaryDto>>>
{
    private readonly IClaimRepository _claimRepository;

    public GetClaimsByStatusQueryHandler(IClaimRepository claimRepository)
    {
        _claimRepository = claimRepository;
    }

    public async Task<Result<PagedResult<ClaimSummaryDto>>> Handle(
        GetClaimsByStatusQuery request,
        CancellationToken cancellationToken)
    {
        var page = PaginationRequest.Create(request.PageNumber, request.PageSize);

        var query = _claimRepository.EntityQuery
            .Where(x => x.Status == request.Status);
        if (request.CustomerId is { } customerId)
            query = query.Where(x => x.CustomerId == customerId);
        query = query.OrderBy(c => c.SubmittedAt);

        var totalCount = await query.CountAsync(cancellationToken);

        var claims = await query
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);

        var response = claims
            .Select(c => new ClaimSummaryDto(
                c.Id.Value,
                c.ClaimNumber.Value,
                c.ShipmentId,
                c.CustomerId,
                c.Status.ToString(),
                c.ClaimAmount.Value,
                c.ClaimAmount.Currency,
                c.SubmittedAt))
            .ToList();

        return Result<PagedResult<ClaimSummaryDto>>.Success(
            new PagedResult<ClaimSummaryDto>(
                response,
                page.PageNumber,
                page.PageSize,
                totalCount));
    }
}
