using API.Errors;
using Application.Common.Interfaces;
using Domain.SharedKernel;
using Domain.Users;
using System.IdentityModel.Tokens.Jwt;

namespace API.Middlewares;

public sealed class BlacklistMiddleware
{
    private readonly RequestDelegate _next;

    public BlacklistMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ITokenBlacklistService blacklist,
        IUserRepository? users = null)
    {
        var authHeader = context.Request.Headers.Authorization.FirstOrDefault();

        if (authHeader is not null && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authHeader["Bearer ".Length..].Trim();

            var handler = new JwtSecurityTokenHandler();

            if (handler.CanReadToken(token))
            {
                var jwtToken = handler.ReadJwtToken(token);
                var jti = jwtToken.Id;

                if (!string.IsNullOrEmpty(jti) &&
                    await blacklist.IsRevokedAsync(jti, context.RequestAborted))
                {
                    // Same Problem Details contract as every other error, so a
                    // client can parse revoked-token responses with the same
                    // code path it uses for controller and exception errors.
                    var problem = ApiProblemDetails.Create(
                        new Error(
                            "Auth.TokenRevoked",
                            "This token has been revoked. Please login again."),
                        context);

                    context.Response.StatusCode =
                        problem.Status ?? StatusCodes.Status401Unauthorized;

                    await context.Response.WriteAsJsonAsync(
                        problem,
                        options: null,
                        contentType: ApiProblemDetails.ContentType,
                        cancellationToken: context.RequestAborted);

                    return;
                }

                // Role and account status can change while an access token is
                // still cryptographically valid. Compare its subject to the
                // persisted domain account on authenticated requests so an
                // old privileged token cannot outlive an admin action.
                if (context.User.Identity?.IsAuthenticated == true)
                {
                    var domainIdValue = context.User.FindFirst("domain_user_id")?.Value;
                    var tokenRole = context.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value
                        ?? context.User.FindFirst("role")?.Value;
                    var validIdentity = users is not null && Guid.TryParse(domainIdValue, out var domainId)
                        ? await users.GetByIdAsync(domainId, context.RequestAborted)
                        : null;
                    var issuedTicksValue = context.User.FindFirst("session_issued_at_ticks")?.Value;
                    var issuedAtIsCurrent = long.TryParse(
                        issuedTicksValue,
                        System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out var issuedTicks);
                    var tokenIssuedAfterPasswordChange = validIdentity?.PasswordChangedAt is not { } passwordChangedAt
                        || (issuedAtIsCurrent && issuedTicks >= passwordChangedAt.Ticks);

                    if (validIdentity is null || !validIdentity.IsActive || validIdentity.IsDeleted ||
                        tokenRole is null || !string.Equals(tokenRole, validIdentity.Role.ToString(), StringComparison.Ordinal) ||
                        !tokenIssuedAfterPasswordChange)
                    {
                        await WriteSessionInvalidAsync(context);
                        return;
                    }
                }
            }
        }

        await _next(context);
    }

    private static async Task WriteSessionInvalidAsync(HttpContext context)
    {
        var problem = ApiProblemDetails.Create(
            new Error("Auth.SessionUnauthorized", "This session is no longer valid. Please sign in again."),
            context);

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: ApiProblemDetails.ContentType,
            cancellationToken: context.RequestAborted);
    }
}
