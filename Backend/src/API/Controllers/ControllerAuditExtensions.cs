using Application.Features.Users;
using Application.Features.Users.Services;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

internal static class ControllerAuditExtensions
{
    public static Task AuditSuccessAsync(
        this ControllerBase controller,
        IAuditService audit,
        Guid entityId,
        string entityType,
        string action,
        CancellationToken ct)
    {
        var actorValue = controller.User.FindFirst("domain_user_id")?.Value;
        if (!Guid.TryParse(actorValue, out var actorId))
            return Task.CompletedTask;

        return audit.LogAsync(new AuditEntry(
            ActorId: actorId,
            Action: action,
            EntityType: entityType,
            EntityId: entityId,
            IpAddress: controller.HttpContext.Connection.RemoteIpAddress?.ToString(),
            Succeeded: true), ct);
    }
}
