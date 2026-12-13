using Application.Common.Interfaces;
using Domain.Users;
using Infrastructure.Identity;
using Infrastructure.Persistence.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Infrastructure.Services;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; init; } = default!;
    public string Audience { get; init; } = default!;
    public string SecretKey { get; init; } = default!;
    public int AccessTokenMinutes { get; init; } = 15;
    public int RefreshTokenDays { get; init; } = 7;
}

public sealed class TokenService : ITokenService
{
    private readonly JwtOptions _options;
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public TokenService(IOptions<JwtOptions> options, AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _options = options.Value;
        _db = db;
        _userManager = userManager;
    }

    public string GenerateAccessToken(TokenClaims claims)
    {
        var issuedAt = DateTime.UtcNow;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var jwtClaims = new[]
        {
            // sub => IdentityId (string) - used by Logout and token operations
            new Claim(JwtRegisteredClaimNames.Sub,   claims.UserId),
            // domain_user_id => DomainUserId (Guid) - used by controllers
            new Claim("domain_user_id",              claims.DomainUserId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, claims.Email),
            new Claim(JwtRegisteredClaimNames.Jti,   Guid.NewGuid().ToString()),
            new Claim("session_issued_at_ticks", issuedAt.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim("username",                    claims.Username),
            new Claim(ClaimTypes.Role,               claims.Role),
        };

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: jwtClaims,
            notBefore: issuedAt,
            expires: issuedAt.AddMinutes(_options.AccessTokenMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        return GenerateSecureToken();
    }

    public ClaimsPrincipal GetPrincipalFromExpiredToken(string token)
    {
        var tokenValidationParameters = new TokenValidationParameters
        {
            ValidateAudience = false,
            ValidateIssuer = false,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey)),
            ValidateLifetime = false
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var principal = tokenHandler.ValidateToken(token, tokenValidationParameters, out SecurityToken securityToken);

        if (securityToken is not JwtSecurityToken jwtSecurityToken ||
            !jwtSecurityToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
            throw new SecurityTokenException("Invalid token");

        return principal;
    }

    public async Task<TokenPair?> RotateRefreshTokenAsync(string refreshTokenValue, CancellationToken ct = default)
    {
        // Refresh tokens are stored as SHA-256 digests, so look the user up by
        // the hash of the presented token rather than the plaintext value.
        var presentedTokenHash = RefreshTokenHasher.Hash(refreshTokenValue);

        var user = await _userManager.Users
            .FirstOrDefaultAsync(u => u.RefreshToken == presentedTokenHash, ct);

        if (user is null || user.RefreshTokenExpiryTime <= DateTime.UtcNow)
            return null;

        // Defence in depth: a still-valid refresh token must not resurrect a
        // deactivated or deleted account.
        // Link the identity record to the domain aggregate through IdentityId;
        // DomainUserId is optional metadata and is not populated for every user.
        var domainUser = await _db.DomainUsers
            .FirstOrDefaultAsync(u => u.IdentityId == user.Id && u.IsActive && !u.IsDeleted, ct);

        if (domainUser is null)
            return null;

        var newTokenValue = GenerateSecureToken();

        // Resolve the real role from the database instead of a hardcoded "User"
        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault() ?? "User";

        var claims = new TokenClaims(
            UserId: user.Id,              // IdentityId (string) - goes into the sub claim
            DomainUserId: domainUser.Id,  // Guid - goes into the domain_user_id claim
            Email: user.Email!,
            Username: user.UserName!,
            Role: role);

        user.RefreshToken = RefreshTokenHasher.Hash(newTokenValue);
        user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(_options.RefreshTokenDays);

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            // Identity persists a concurrency stamp with the refresh-token
            // digest. If two requests race with the same token, only the first
            // can rotate it; the loser must re-authenticate rather than get a
            // server error (or mint a second usable token).
            if (updateResult.Errors.Any(error => error.Code == "ConcurrencyFailure"))
                return null;

            throw new InvalidOperationException(
                "Failed to persist the rotated refresh token: " +
                string.Join(" | ", updateResult.Errors.Select(e => e.Description)));
        }

        return new TokenPair(
            AccessToken: GenerateAccessToken(claims),
            RefreshToken: newTokenValue,
            AccessTokenExpiresAt: DateTime.UtcNow.AddMinutes(_options.AccessTokenMinutes),
            RefreshTokenExpiresAt: user.RefreshTokenExpiryTime,
            UserId: domainUser.Id);
    }

    public async Task RevokeRefreshTokenAsync(string userId, CancellationToken ct = default)
    {
        var identityUser = await _userManager.FindByIdAsync(userId);

        if (identityUser is null) return;

        identityUser.RefreshToken = null;
        identityUser.RefreshTokenExpiryTime = null;

        var result = await _userManager.UpdateAsync(identityUser);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException("Failed to revoke refresh token.");
        }
    }

    private static string GenerateSecureToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
}
