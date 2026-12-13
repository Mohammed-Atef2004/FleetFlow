using Application.Features.Shipment.DTOs;
using Domain.Shipments;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Shipment.Queries.GetAll;

public sealed class GetAllShipmentsQueryHandler
    : IRequestHandler<GetAllShipmentsQuery, Result<PagedResult<ShipmentListDto>>>
{
    private readonly IShipmentRepository _shipmentRepository;
    private readonly IMapper _mapper;

    public GetAllShipmentsQueryHandler(
        IShipmentRepository shipmentRepository,
        IMapper mapper)
    {
        _shipmentRepository = shipmentRepository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<ShipmentListDto>>> Handle(
        GetAllShipmentsQuery request,
        CancellationToken cancellationToken)
    {
        var page = PaginationRequest.Create(request.PageNumber, request.PageSize);

        var query = _shipmentRepository.EntityQuery;

        if (request.OwnerUserId is { } ownerUserId)
            query = query.Where(s => s.OwnerUserId == ownerUserId);

        if (request.Status is { } status)
            query = query.Where(s => s.Tracking.Status == status);

        query = query.OrderByDescending(s => s.CreatedAt);

        // Count and page on the same filtered query so TotalCount always
        // describes the filtered set, not the whole table.
        var totalCount = await query.CountAsync(cancellationToken);

        var shipments = await query
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);

        return Result<PagedResult<ShipmentListDto>>.Success(new PagedResult<ShipmentListDto>(
            _mapper.Map<List<ShipmentListDto>>(shipments),
            page.PageNumber,
            page.PageSize,
            totalCount));
    }
}
