using System.IdentityModel.Tokens.Jwt;

namespace API.Middleware;

/// <summary>Prevents public shared staff demo accounts from changing user access.</summary>
public sealed class PublicDemoAccountGuardMiddleware
{
    private readonly RequestDelegate _next;
    private readonly HashSet<string> _publicStaffEmails;

    public PublicDemoAccountGuardMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        _publicStaffEmails = new[]
        {
            configuration["Seed:DemoCustomer:Email"],
            configuration["Seed:DemoDispatcher:Email"],
            configuration["Seed:DemoAdmin:Email"],
            configuration["Seed:DemoSuperAdmin:Email"]
        }
        .Where(email => !string.IsNullOrWhiteSpace(email))
        .Select(email => email!.Trim())
        .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var isUserManagementMutation =
            context.Request.Path.StartsWithSegments("/api/admin/users", StringComparison.OrdinalIgnoreCase) &&
            !HttpMethods.IsGet(context.Request.Method) &&
            !HttpMethods.IsHead(context.Request.Method) &&
            !HttpMethods.IsOptions(context.Request.Method);

        var path = context.Request.Path.Value ?? string.Empty;
        var isCredentialMutation = HttpMethods.IsPost(context.Request.Method) ||
            HttpMethods.IsPut(context.Request.Method) || HttpMethods.IsPatch(context.Request.Method) ||
            HttpMethods.IsDelete(context.Request.Method);
        isCredentialMutation &= path.Equals("/api/profile/change-password", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/profile/change-email", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/security/confirm-2fa-setup", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/security/2fa/disable", StringComparison.OrdinalIgnoreCase);

        var email = context.User.FindFirst(JwtRegisteredClaimNames.Email)?.Value;
        if ((isUserManagementMutation || isCredentialMutation) && context.User.Identity?.IsAuthenticated == true &&
            email is not null && _publicStaffEmails.Contains(email))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                title = "Shared demo accounts cannot change access or sign-in security settings.",
                status = StatusCodes.Status403Forbidden
            });
            return;
        }

        await _next(context);
    }
}
