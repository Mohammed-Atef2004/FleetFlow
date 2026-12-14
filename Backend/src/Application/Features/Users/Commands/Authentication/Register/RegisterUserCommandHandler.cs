using Application.Common;
using Application.Common.Settings;
using Application.Features.Users.Services;
using Domain.Users;
using Domain.Users.Errors;
using Domain.Users.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using System.Text;

namespace Application.Features.Users.Commands.Authentication.Register;

public sealed class RegisterUserCommandHandler : IRequestHandler<RegisterUserCommand, Result<Guid>>
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIdentityService _identity;
    private readonly IEmailService _emailService;
    private readonly IAuditService _auditService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ApiSettings _apiSettings;
    private readonly EmailSettings _emailSettings;

    public RegisterUserCommandHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IIdentityService identity,
        IEmailService emailService,
        IAuditService auditService,
        IHttpContextAccessor httpContextAccessor,
        IOptions<ApiSettings> apiOptions,
        IOptions<EmailSettings> emailOptions)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _identity = identity;
        _emailService = emailService;
        _auditService = auditService;
        _httpContextAccessor = httpContextAccessor;
        _apiSettings = apiOptions.Value;
        _emailSettings = emailOptions.Value;
    }

    public async Task<Result<Guid>> Handle(RegisterUserCommand command, CancellationToken ct)
    {
        var ipAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        var emailResult = Email.Create(command.Email);
        if (emailResult.IsFailure)
            return Result<Guid>.Failure(emailResult.Error);

        var usernameResult = Username.Create(command.Username);
        if (usernameResult.IsFailure)
            return Result<Guid>.Failure(usernameResult.Error);

        // Fail fast before creating the identity record, otherwise a taken
        // email/username would leave an orphaned identity user behind.
        if (await _userRepository.ExistsByEmailAsync(emailResult.Value, ct))
            return Result<Guid>.Failure(RulesErrors.EmailMustBeUnique);

        if (await _userRepository.ExistsByUsernameAsync(usernameResult.Value, ct))
            return Result<Guid>.Failure(RulesErrors.UsernameMustBeUnique);

        // Identity expects normalized (trimmed + lower-cased) values; pass the
        // value objects instead of the raw command strings.
        var identityResult = await _identity.CreateUserAsync(
            emailResult.Value.Value,
            usernameResult.Value.Value,
            command.Password,
            ct);

        if (identityResult.IsFailure)
            return Result<Guid>.Failure(identityResult.Error);

        var identityId = identityResult.Value;

        var userResult = User.Create(
            identityId,
            emailResult.Value,
            usernameResult.Value,
            command.FirstName,
            command.LastName,
            isEmailTaken: false,
            isUsernameTaken: false,
            UserRole.Customer);

        if (userResult.IsFailure)
        {
            await _identity.DeleteUserAsync(identityId, ct);
            return Result<Guid>.Failure(userResult.Error);
        }

        var user = userResult.Value;

        // Keep the identity role store in sync with the domain role: the
        // refresh-token flow resolves the role from Identity, not the domain.
        var roleResult = await _identity.AssignRoleAsync(identityId, user.Role, ct);
        if (roleResult.IsFailure)
        {
            await _identity.DeleteUserAsync(identityId, ct);
            return Result<Guid>.Failure(roleResult.Error);
        }

        await _userRepository.AddAsync(user);
        await _unitOfWork.CompleteAsync(ct);

        await _auditService.LogAsync(new AuditEntry(
            ActorId: user.Id,
            Action: AuditActions.UserRegistered,
            EntityType: nameof(User),
            EntityId: user.Id,
            IpAddress: ipAddress,
            Succeeded: true), ct);

        var token = await _identity.GenerateEmailConfirmationTokenAsync(identityId, ct);

        // Console/Log delivery only writes the message to the API log, so the
        // confirmation link can never reach a real inbox. Confirm the account
        // inline instead; otherwise every demo sign-up dead-ends on "check
        // your email" and login keeps resending a link nobody can open.
        if (_emailSettings.IsConsoleDelivery || _emailSettings.IsDemoDelivery)
        {
            var identityConfirm = await _identity.ConfirmEmailAsync(identityId, token, ct);
            var domainConfirm = identityConfirm.IsSuccess
                ? user.ConfirmEmail()
                : Result.Failure(identityConfirm.Error);

            if (domainConfirm.IsFailure)
            {
                await _auditService.LogAsync(new AuditEntry(
                    ActorId: user.Id,
                    Action: AuditActions.UserConfirmEmail,
                    EntityType: nameof(User),
                    EntityId: user.Id,
                    IpAddress: ipAddress,
                    Succeeded: false,
                    FailureReason: domainConfirm.Error.Message), ct);

                // The account exists; the confirmation endpoint can still
                // recover it, so registration itself is not a failure.
                return Result<Guid>.Success(user.Id);
            }

            _userRepository.Update(user);
            await _unitOfWork.CompleteAsync(ct);

            await _auditService.LogAsync(new AuditEntry(
                ActorId: user.Id,
                Action: AuditActions.UserConfirmEmail,
                EntityType: nameof(User),
                EntityId: user.Id,
                IpAddress: ipAddress,
                Succeeded: true), ct);

            return Result<Guid>.Success(user.Id);
        }

        // SMTP delivery: keep the existing click-the-link-in-the-email flow.
        byte[] tokenBytes = Encoding.UTF8.GetBytes(token);
        string safeToken = Base64Url.Encode(tokenBytes);
        var confirmationLink = $"{_apiSettings.ClientBaseUrl}/auth/confirm-email?userId={user.Id}&token={safeToken}";
        var emailResult2 = await _emailService.SendConfirmationEmailAsync(
            user.Email.Value,
            user.FullName.DisplayName,
            confirmationLink,
            ct);

        if (emailResult2.IsFailure)
        {
            // The user IS created and persisted — reporting failure here
            // would make a retry hit "email/username taken". The login
            // flow re-sends the activation link for unconfirmed accounts,
            // so a failed email send is an operational issue, not a
            // failed registration.
            await _auditService.LogAsync(new AuditEntry(
                ActorId: user.Id,
                Action: AuditActions.UserRegistered,
                EntityType: nameof(User),
                EntityId: user.Id,
                IpAddress: ipAddress,
                Succeeded: false,
                FailureReason: $"Confirmation email failed: {emailResult2.Error.Message}"), ct);
        }

        return Result<Guid>.Success(user.Id);
    }
}
