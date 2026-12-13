using Application.Features.Claims.DTOs;
using Domain.Claims;
using Domain.Claims.Errors;
using Domain.Claims.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Claims.Queries.GetClaimDetails;

public record GetClaimDetailsQuery(Guid ClaimId, Guid? CustomerId = null) : IRequest<Result<ClaimDto>>;

public sealed class GetClaimDetailsQueryHandler
    : IRequestHandler<GetClaimDetailsQuery, Result<ClaimDto>>
{
    private readonly IClaimRepository _claimRepository;

    public GetClaimDetailsQueryHandler(IClaimRepository claimRepository)
    {
        _claimRepository = claimRepository;
    }

    public async Task<Result<ClaimDto>> Handle(
        GetClaimDetailsQuery request,
        CancellationToken cancellationToken)
    {
        var query = _claimRepository.EntityQuery
            .Where(x => x.Id == new ClaimId(request.ClaimId));
        if (request.CustomerId is { } customerId)
            query = query.Where(x => x.CustomerId == customerId);
        var claim = await query.FirstOrDefaultAsync(cancellationToken);

        if (claim is null)
            return Result<ClaimDto>.Failure(ClaimErrors.NotFound);

        var dto = new ClaimDto(
            Id: claim.Id.Value,
            ClaimNumber: claim.ClaimNumber.Value,
            ShipmentId: claim.ShipmentId,
            CustomerId: claim.CustomerId,
            Status: claim.Status.ToString(),
            ClaimAmount: claim.ClaimAmount.Value,
            ClaimCurrency: claim.ClaimAmount.Currency,
            ApprovedAmount: claim.ApprovedAmount?.Value,
            ApprovedCurrency: claim.ApprovedAmount?.Currency,
            Description: claim.Description,
            RejectionReason: claim.RejectionReason,
            SubmittedAt: claim.SubmittedAt,
            ReviewedAt: claim.ReviewedAt,
            ProcessedAt: claim.ProcessedAt,
            Document: claim.SupportingDocument is null ? null : new ClaimDocumentDto(
                claim.SupportingDocument.FileName,
                claim.SupportingDocument.FileUrl,
                claim.SupportingDocument.ContentType,
                claim.SupportingDocument.FileSizeBytes,
                claim.SupportingDocument.UploadedAt),
            Items: claim.Items.Select(i => new ClaimItemDto(
                i.Id,
                i.Description,
                i.UnitValue.Value,
                i.UnitValue.Currency,
                i.Quantity,
                i.TotalValue.Value)).ToList()
        );

        return Result<ClaimDto>.Success(dto);
    }
}
