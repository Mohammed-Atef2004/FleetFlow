using Domain.SharedKernel;
using Domain.Users.Errors;
using Domain.Users.Events;
using Domain.Users.Rules;
using Domain.Users.ValueObjects;

namespace Domain.Users;


public sealed class User : AggregateRoot<Guid>
{
    /// <summary>Reference to the Identity Provider record (e.g. ASP.NET Identity).</summary>
    public string IdentityId { get; private set; } = default!;

    public Email Email { get; private set; } = default!;
    public Username Username { get; private set; } = default!;
    public FullName FullName { get; private set; } = default!;
    public PhoneNumber? PhoneNumber { get; private set; }   // optional

    // ─── Authorization ─────────────────────────────────────────────────────────
    public UserRole Role { get; private set; }

    // ─── Lifecycle ─────────────────────────────────────────────────────────────
    public bool IsActive { get; private set; }
    public bool IsEmailConfirmed { get; private set; }

    // IsDeleted / DeletedAtUtc are inherited from Entity and mapped by EF.

    public DateTime RegisteredAt { get; private set; }
    public string? DeleteReason { get; private set; }


    public DateTime? LastLoginAt { get; private set; }

    public int FailedLoginAttempts { get; private set; }

    public DateTime? LockedUntil { get; private set; }

    // ─── 2FA ───────────────────────────────────────────────────────────────────

    public bool IsTwoFactorEnabled { get; private set; }

    /// <summary>
    /// Base-32 TOTP secret.  Stored encrypted at-rest by the Infrastructure layer.
    /// Exposed here as a plain string so the domain stays persistence-ignorant.
    /// </summary>
    public string? TwoFactorSecret { get; private set; }

    // ─── Password History ──────────────────────────────────────────────────────

    /// <summary>
    /// Stores the last N password hashes (BCrypt).
    /// The Application layer is responsible for hashing; the domain records history.
    /// </summary>
    private readonly List<string> _passwordHashes = new();
    public IReadOnlyList<string> PasswordHashes => _passwordHashes.AsReadOnly();

    /// <summary>UTC timestamp of the most recent password change.</summary>
    public DateTime? PasswordChangedAt { get; private set; }

    // ─── Constructor / Factory ─────────────────────────────────────────────────

    private User() { }

    private User(
        Guid id,
        string identityId,
        Email email,
        Username username,
        FullName fullName,
        UserRole role) : base(id)
    {
        IdentityId = identityId;
        Email = email;
        Username = username;
        FullName = fullName;
        Role = role;
        IsActive = true;
        IsEmailConfirmed = false;
        RegisteredAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Creates a new user, enforcing email + username uniqueness.
    /// </summary>
    public static Result<User> Create(
        string identityId,
        Email email,
        Username username,
        string firstName,
        string lastName,
        bool isEmailTaken,
        bool isUsernameTaken,
        UserRole role = UserRole.Customer)
    {
        // ── Validate identity reference ──
        if (string.IsNullOrWhiteSpace(identityId))
            return Result<User>.Failure(UserErrors.InvalidIdentityReference);

        // ── Build Value Objects ──

        var fullNameResult = FullName.Create(firstName, lastName);
        if (fullNameResult.IsFailure)
            return Result<User>.Failure(fullNameResult.Error);

        // ── Enforce business rules ──
        var user = new User(
            Guid.NewGuid(),
            identityId,
            email,
            username,
            fullNameResult.Value,
            role);

        var emailUnique = user.CheckRule(new UserEmailMustBeUniqueRule(isEmailTaken));
        if (emailUnique.IsFailure)
            return Result<User>.Failure(emailUnique.Error);

        var usernameUnique = user.CheckRule(new UsernameMustBeUniqueRule(isUsernameTaken));
        if (usernameUnique.IsFailure)
            return Result<User>.Failure(usernameUnique.Error);

        // ── Raise domain event ──
        user.AddDomainEvent(new UserRegisteredDomainEvent(
            user.Id,
            user.Email.Value,
            user.FullName.DisplayName,
            user.Username.Value,
            user.Role));

        return Result<User>.Success(user);
    }

    // ─── Profile Operations ────────────────────────────────────────────────────

    public Result ChangeName(string firstName, string lastName)
    {
        var availabilityResult = CheckAvailability();
        if (availabilityResult.IsFailure)
            return availabilityResult;

        var result = FullName.Create(firstName, lastName);
        if (result.IsFailure) return Result.Failure(result.Error);

        var oldName = FullName.DisplayName;
        FullName = result.Value;

        AddDomainEvent(new UserNameChangedDomainEvent(Id, oldName, FullName.DisplayName));
        return Result.Success();
    }

    public Result CanUpdateEmail(bool isEmailTaken)
    {
        var ruleResult = CheckRule(new UserEmailMustBeUniqueRule(isEmailTaken));
        if (ruleResult.IsFailure)
            return ruleResult;
        return Result.Success();
    }

    public Result UpdateEmail(Email newEmail, bool isEmailTaken)
    {
        var checkResult = CanUpdateEmail(isEmailTaken);
        if(checkResult.IsFailure)
            return checkResult;
        var oldEmail = Email.Value;
        Email = newEmail;
        AddDomainEvent(new UserEmailChangedDomainEvent(Id, oldEmail, Email.Value));
        return Result.Success();
    }
    public Result SetPhoneNumber(string phoneNumber)
    {
        var availabilityResult = CheckAvailability();
        if (availabilityResult.IsFailure)
            return availabilityResult;

        var result = PhoneNumber.Create(phoneNumber);
        if (result.IsFailure) return Result.Failure(result.Error);

        var oldPhone = PhoneNumber?.Value;
        PhoneNumber = result.Value;

        AddDomainEvent(new UserPhoneNumberChangedDomainEvent(Id, oldPhone, PhoneNumber.Value));
        return Result.Success();
    }

    public Result RemovePhoneNumber()
    {
        var availabilityResult = CheckAvailability();
        if (availabilityResult.IsFailure)
            return availabilityResult;

        var oldPhone = PhoneNumber?.Value;
        PhoneNumber = null;

        AddDomainEvent(new UserPhoneNumberChangedDomainEvent(Id, oldPhone, null));
        return Result.Success();
    }

    // ─── Role Operations ───────────────────────────────────────────────────────

    /// <summary>
    /// Validates a role change without mutating the aggregate. Callers run this
    /// before touching the identity role store so a rejected change never
    /// leaves the two stores out of sync.
    /// </summary>
    public Result CanChangeRole(UserRole newRole)
    {
        var availabilityResult = CheckAvailability();
        if (availabilityResult.IsFailure)
            return availabilityResult;

        // The seeded system owner is protected from demotion as well as deletion.
        if (Role == UserRole.SuperAdmin)
            return Result.Failure(UserErrors.CannotChangeSuperAdminRole);

        if (Role == newRole)
            return Result.Failure(UserErrors.RoleAlreadyAssigned);

        // SuperAdmin is only seeded, never assigned through normal flow
        if (newRole == UserRole.SuperAdmin)
            return Result.Failure(UserErrors.CannotAssignSuperAdminRole);

        return Result.Success();
    }

    public Result ChangeRole(UserRole newRole)
    {
        var checkResult = CanChangeRole(newRole);
        if (checkResult.IsFailure)
            return checkResult;

        var oldRole = Role;
        Role = newRole;

        AddDomainEvent(new UserRoleChangedDomainEvent(Id, oldRole, newRole));
        return Result.Success();
    }

    // ─── Lifecycle Operations ─────────────────────────────────────────────────

    public Result ConfirmEmail()
    {
        if (IsDeleted) return Result.Failure(UserErrors.AlreadyDeleted);
        if (!IsActive) return Result.Failure(UserErrors.Deactivated);

        if (IsEmailConfirmed) return Result.Success();

        IsEmailConfirmed = true;
        AddDomainEvent(new UserEmailConfirmedDomainEvent(Id));
        return Result.Success();
    }
    public Result Deactivate(string reason)
    {
        if (Role == UserRole.SuperAdmin)
            return Result.Failure(UserErrors.CannotDeactivateSuperAdmin);

        if (!IsActive)
            return Result.Failure(UserErrors.Deactivated);

        IsActive = false;

        AddDomainEvent(new UserDeactivatedDomainEvent(Id, reason));
        return Result.Success();
    }

    public Result Reactivate()
    {
        if (IsDeleted) return Result.Failure(UserErrors.AlreadyDeleted);
        if (IsActive) return Result.Failure(UserErrors.AlreadyActive);

        IsActive = true;

        AddDomainEvent(new UserReactivatedDomainEvent(Id));
        return Result.Success();
    }

    /// <summary>Soft delete — data is retained, user cannot log in.</summary>
    public Result Delete(string reason)
    {
        if (Role == UserRole.SuperAdmin)
            return Result.Failure(UserErrors.CannotDeleteSuperAdmin);

        if (IsDeleted)
            return Result.Failure(UserErrors.AlreadyDeleted);

        IsActive = false;
        DeleteReason = reason;

        // Base implementation stamps IsDeleted + DeletedAtUtc.
        Delete();

        AddDomainEvent(new UserDeletedDomainEvent(Id, Email.Value, reason));
        return Result.Success();
    }

    // ─── Security Operations ──────────────────────────────────────────────────

    /// <summary>
    /// Records a successful login.  Resets lockout counters.
    /// </summary>
    public Result RecordSuccessfulLogin(string ipAddress)
    {
        var availabilityResult = CheckAvailability();
        if (availabilityResult.IsFailure)
            return availabilityResult;

        FailedLoginAttempts = 0;
        LockedUntil = null;
        LastLoginAt = DateTime.UtcNow;

        AddDomainEvent(new UserLoggedInSuccessfullyDomainEvent(Id, ipAddress, LastLoginAt.Value));
        return Result.Success();
    }

    /// <summary>
    /// Records a failed login attempt and locks the account when the threshold
    /// is exceeded. An expired lock is cleared first so the counter starts a
    /// fresh window instead of keeping the account locked forever.
    /// </summary>
    public Result RecordFailedLogin(string ipAddress, DateTime? nowUtc = null)
    {
        if (IsDeleted)
            return Result.Failure(UserErrors.AlreadyDeleted);

        var now = nowUtc ?? DateTime.UtcNow;

        if (LockedUntil.HasValue && LockedUntil.Value <= now)
        {
            LockedUntil = null;
            FailedLoginAttempts = 0;
        }

        // Already locked: record the attempt but do not extend the lock or
        // keep growing the counter.
        if (LockedUntil.HasValue)
        {
            AddDomainEvent(new UserLoginAttemptFailedDomainEvent(Id, FailedLoginAttempts, ipAddress));
            return Result.Success();
        }

        FailedLoginAttempts++;

        AddDomainEvent(new UserLoginAttemptFailedDomainEvent(Id, FailedLoginAttempts, ipAddress));

        var lockoutRule = CheckRule(new AccountLockoutRule(FailedLoginAttempts));
        if (lockoutRule.IsFailure)
        {
            // Lock for 15 minutes
            LockedUntil = now.AddMinutes(15);
            AddDomainEvent(new UserAccountLockedDomainEvent(Id, LockedUntil.Value));
        }

        return Result.Success();
    }

    /// <summary>Manually unlocks an account (Admin action).</summary>
    public Result UnlockAccount()
    {
        FailedLoginAttempts = 0;
        LockedUntil = null;

        AddDomainEvent(new UserAccountUnlockedDomainEvent(Id));
        return Result.Success();
    }

    // ─── 2FA ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Enables TOTP-based 2FA.  The secret must be generated + verified
    /// by the Application layer before calling this method.
    /// </summary>
    public Result EnableTwoFactor(string secret)
    {
        if (IsTwoFactorEnabled)
            return Result.Failure(UserErrors.TwoFactorAlreadyEnabled);

        if (string.IsNullOrWhiteSpace(secret))
            return Result.Failure(UserErrors.InvalidTwoFactorSecret);

        TwoFactorSecret = secret;
        IsTwoFactorEnabled = true;

        AddDomainEvent(new UserTwoFactorEnabledDomainEvent(Id));
        return Result.Success();
    }

    public Result DisableTwoFactor()
    {
        if (!IsTwoFactorEnabled)
            return Result.Failure(UserErrors.TwoFactorNotEnabled);

        TwoFactorSecret = null;
        IsTwoFactorEnabled = false;

        AddDomainEvent(new UserTwoFactorDisabledDomainEvent(Id));
        return Result.Success();
    }

    // ─── Password History ─────────────────────────────────────────────────────

    /// <summary>
    /// Records a new password hash.
    /// The Application layer must check reuse BEFORE calling this
    /// (using <see cref="PasswordHashes"/> + a hash-compare service),
    /// then pass the <paramref name="isPasswordReused"/> result here.
    /// </summary>
    public Result RecordPasswordChange(string newPasswordHash, bool isPasswordReused)
    {
        var availabilityResult = CheckAvailability();
        if (availabilityResult.IsFailure)
            return availabilityResult;

        var reuseRule = CheckRule(new PasswordMustNotBeReusedRule(isPasswordReused));
        if (reuseRule.IsFailure) return Result.Failure(reuseRule.Error);

        _passwordHashes.Add(newPasswordHash);

        // Keep only the last N hashes (trim older ones)
        const int maxHistory = PasswordMustNotBeReusedRule.HistoryDepth;
        while (_passwordHashes.Count > maxHistory)
            _passwordHashes.RemoveAt(0);

        PasswordChangedAt = DateTime.UtcNow;

        AddDomainEvent(new UserPasswordChangedDomainEvent(Id, PasswordChangedAt.Value));
        return Result.Success();
    }

    // ─── Private Helpers ──────────────────────────────────────────────────────

    /// <summary>
    /// Validates password reuse without mutating the aggregate. Callers run
    /// this BEFORE changing the password in the identity store so a rejected
    /// password can never leave the two stores out of sync.
    /// </summary>
    public Result EnsurePasswordIsNotReused(bool isPasswordReused)
        => CheckRule(new PasswordMustNotBeReusedRule(isPasswordReused));

    /// <summary>
    /// Deleted or deactivated accounts cannot start sensitive flows
    /// (password reset, email change, 2FA management). Lockout is
    /// intentionally ignored: proving control of the mailbox is enough to
    /// reset a password.
    /// </summary>
    public Result EnsureAccountIsUsable()
    {
        if (IsDeleted)
            return Result.Failure(UserErrors.AccountDeleted);

        if (!IsActive)
            return Result.Failure(UserErrors.Deactivated);

        return Result.Success();
    }

    /// <summary>Succeeds when the account is usable and not currently locked.</summary>
    public Result CheckAvailability()
    {
        var usable = EnsureAccountIsUsable();
        if (usable.IsFailure)
            return usable;

        if (IsLockedOut())
            return Result.Failure(UserErrors.AccountLocked);

        return Result.Success();
    }
    /// <summary>True when a lockout is currently in effect.</summary>
    private bool IsLockedOut() =>
        LockedUntil.HasValue && LockedUntil.Value > DateTime.UtcNow;
}
