using Domain.SharedKernel;

namespace Domain.Users.Errors;

/// <summary>
/// Central catalogue of user/security errors. Error codes are part of the
/// public API contract, so they are kept stable even when the members are
/// reorganised.
/// </summary>
public static class UserErrors
{
    // ─── Generic ──────────────────────────────────────────────────────────────

    public static readonly Error NotFound =
        new("User.NotFound", "The requested user does not exist.");

    public static readonly Error SameEmail =
        new("User.SameEmail", "The new email address cannot be the same as the current one.");

    public static readonly Error Deactivated =
        new("User.Deactivated", "This user account has been deactivated.");

    public static readonly Error AlreadyDeleted =
        new("User.AlreadyDeleted", "This user account has already been deleted.");

    public static readonly Error AlreadyActive =
        new("User.AlreadyActive", "This user account is already active.");

    public static readonly Error InvalidIdentityReference =
        new("User.InvalidIdentityReference", "The provided identity ID is null or empty.");

    public static readonly Error CannotDeleteSuperAdmin =
        new("User.CannotDeleteSuperAdmin", "SuperAdmin accounts cannot be deleted.");

    public static readonly Error CannotDeactivateSuperAdmin =
        new("User.CannotDeactivateSuperAdmin", "SuperAdmin accounts cannot be deactivated.");

    public static readonly Error RoleAlreadyAssigned =
        new("User.RoleAlreadyAssigned", "The user already has this role.");

    public static readonly Error CannotAssignSuperAdminRole =
        new("User.CannotAssignSuperAdminRole", "SuperAdmin role cannot be assigned through normal operations.");

    public static readonly Error CannotChangeSuperAdminRole =
        new("User.CannotChangeSuperAdminRole", "The seeded SuperAdmin role cannot be changed through normal operations.");

    public static readonly Error AdminRoleManagementForbidden =
        new("User.AdminRoleManagementForbidden", "Only SuperAdmin can grant or change Admin accounts.");

    public static readonly Error AdminAccountManagementForbidden =
        new("User.AdminAccountManagementForbidden", "You are not allowed to modify this protected account.");

    public static readonly Error InvalidCredentials =
        new("User.InvalidCredentials", "Invalid email or password.");

    // Used by authenticated profile/security flows when the password supplied
    // in the request body is wrong. Deliberately distinct from
    // InvalidCredentials so the API can answer 400 instead of 401 and the
    // client does not interpret it as an expired session and log the user out.
    public static readonly Error InvalidCurrentPassword =
        new("User.InvalidCurrentPassword", "The current password is incorrect.");

    public static readonly Error EmailNotConfirmed =
        new("User.EmailNotConfirmed", "Please confirm your email address before logging in.");

    public static readonly Error AccountDeleted =
        new("User.AccountDeleted", "This account has been deleted and cannot be accessed.");

    public static readonly Error NotAuthenticated =
        new("User.NotAuthenticated", "The request is not associated with an authenticated user.");

    // ─── Security ─────────────────────────────────────────────────────────────

    public static readonly Error AccountLocked =
        new("User.Security.AccountLocked",
            "Account is temporarily locked due to too many failed login attempts.");

    public static readonly Error TwoFactorAlreadyEnabled =
        new("User.Security.TwoFactorAlreadyEnabled", "Two-factor authentication is already enabled.");

    public static readonly Error TwoFactorNotEnabled =
        new("User.Security.TwoFactorNotEnabled", "Two-factor authentication is not enabled.");

    public static readonly Error InvalidTwoFactorSecret =
        new("User.Security.InvalidTwoFactorSecret", "Two-factor secret cannot be empty.");

    public static readonly Error PasswordAlreadyUsed =
        new("User.Security.PasswordAlreadyUsed",
            "This password was used recently. Please choose a different password.");

    public static readonly Error InvalidEmailToken =
        new("User.Security.InvalidEmailToken", "The provided email token is invalid or expired.");

    public static readonly Error InvalidTotpCode =
        new("User.Security.InvalidTotpCode", "The provided TotpCode is invalid.");

    // Used only by the login 2FA step. A wrong code during login is an
    // authentication failure (401); the same mistake in an authenticated
    // profile flow is a bad request (400) and must not end the session.
    public static readonly Error InvalidLoginCode =
        new("User.Security.InvalidLoginCode",
            "The verification code is invalid. Please try again.");

    public static readonly Error TwoFactorCodeRequired =
        new("User.Security.TwoFactorCodeRequired",
            "A two-factor authentication code is required for this account.");

    public static readonly Error TokenGenerationFailed =
        new("User.Security.TokenGenerationFailed",
            "An error occurred while generating the security token. Please try again.");

    // A refresh token that is unknown, already rotated or expired. This is an
    // authentication failure (401) because the caller must sign in again.
    public static readonly Error InvalidRefreshToken =
        new("User.Security.InvalidRefreshToken",
            "The refresh token is invalid or has expired. Please sign in again.");
}
