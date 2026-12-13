using Application.Features.Shipment.DTOs;
using Domain.Shipments.Enums;

namespace Application.Features.Shipment.Queries.GetAll;

/// <summary>Lists shipments, optionally filtered by status.</summary>
public sealed record GetAllShipmentsQuery(
    ShipmentStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20,
    Guid? OwnerUserId = null)
    : IRequest<Result<PagedResult<ShipmentListDto>>>;
