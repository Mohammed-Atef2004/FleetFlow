namespace API.Security;

/// <summary>
/// Named rate-limit policies. Keeping the names in one place prevents the
/// registration in <c>Program</c> and the <c>[EnableRateLimiting]</c>
/// attributes from drifting apart (a typo would silently disable the limit).
/// </summary>
public static class RateLimitPolicies
{
    /// <summary>
    /// Applied to the anonymous authentication endpoints (login, register,
    /// password reset, 2FA verification) so credential stuffing and email
    /// bombing are throttled per client IP.
    /// </summary>
    public const string Authentication = "authentication";

    /// <summary>Limits public attempts to validate email confirmation links.</summary>
    public const string EmailVerification = "email-verification";

    /// <summary>Limits authenticated requests that send email-change messages.</summary>
    public const string EmailChange = "email-change";

    /// <summary>Caps paid AI-provider calls per authenticated account.</summary>
    public const string Ai = "ai";
}
