using Domain.Shipments;
using Domain.Shipments.ValueObjects;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace API.Security;

/// <summary>
/// Hides shipments owned by another customer across every route that carries
/// a shipment id. Staff access is governed by the controller/action role rules.
/// </summary>
public sealed class ShipmentOwnershipFilter(IShipmentRepository shipments) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var principal = context.HttpContext.User;
        if (!principal.IsInRole("Customer") ||
            context.RouteData.Values["shipmentId"] is not { } rawId)
        {
            await next();
            return;
        }

        if (!Guid.TryParse(rawId.ToString(), out var shipmentGuid) ||
            !Guid.TryParse(principal.FindFirstValue("domain_user_id"), out var ownerId))
        {
            context.Result = new NotFoundResult();
            return;
        }

        var shipment = await shipments.GetByIdAsync(
            new ShipmentId(shipmentGuid), context.HttpContext.RequestAborted);

        if (shipment is null || shipment.OwnerUserId != ownerId)
        {
            context.Result = new NotFoundResult();
            return;
        }

        await next();
    }
}
