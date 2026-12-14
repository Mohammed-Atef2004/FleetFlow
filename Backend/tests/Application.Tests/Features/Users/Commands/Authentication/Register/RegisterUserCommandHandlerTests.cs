using Application.Common.Settings;
using Application.Features.Users;
using Application.Features.Users.Commands.Authentication.Register;
using Application.Tests.Fakes;
using Domain.Users;
using Domain.Users.Errors;
using Domain.Users.ValueObjects;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace Application.Tests.Features.Users.Commands.Authentication.Register;

/// <summary>
/// Use-case tests for RegisterUserCommandHandler: fail-fast uniqueness,
/// normalized values handed to Identity, identity role assignment, and the
/// "email failed but the account exists" contract.
/// </summary>
public class RegisterUserCommandHandlerTests
{
    private readonly FakeUserRepository _repo = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeIdentityService _identity = new();
    private readonly FakeEmailService _email = new();
    private readonly FakeAuditService _audit = new();
    private readonly TestHttpContextAccessor _http = new();
    private readonly RegisterUserCommandHandler _handler;

    public RegisterUserCommandHandlerTests()
    {
        _handler = new RegisterUserCommandHandler(
            _repo,
            _uow,
            _identity,
            _email,
            _audit,
            _http,
            Options.Create(new ApiSettings { BaseUrl = "https://localhost:7163" }),
            Options.Create(new EmailSettings { DeliveryMode = "Smtp" }));
    }

    private static RegisterUserCommand Command(
        string email = "NewUser@Example.COM",
        string username = "NewUser")
        => new(email, username, "Password1!", "John", "Doe");

    private static User ExistingUser(
        string email = "taken@example.com",
        string username = "taken")
        => User.Create(
            "identity-x",
            Email.Create(email).Value,
            Username.Create(username).Value,
            "Jane", "Doe", false, false).Value;

    [Fact]
    public async Task Handle_NewUser_ShouldPersist_AssignRole_AndSendEmail()
    {
        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();

        _repo.Added.Should().ContainSingle();
        _repo.Added[0].Role.Should().Be(UserRole.Customer);

        // Identity receives normalized values, not the raw command strings.
        _identity.CreatedUsers.Should().ContainSingle()
            .Which.Should().Be(("newuser@example.com", "newuser"));

        _identity.AssignedRoles.Should().ContainSingle(r => r.Role == UserRole.Customer);
        _email.SentCount.Should().Be(1);
        _audit.Entries.Should().Contain(e => e.Action == AuditActions.UserRegistered && e.Succeeded);
    }

    [Fact]
    public async Task Handle_ExistingEmail_ShouldFailFast_WithoutCreatingIdentityUser()
    {
        await _repo.AddAsync(ExistingUser(email: "newuser@example.com"));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.Error.Should().Be(RulesErrors.EmailMustBeUnique);
        _identity.CreatedUsers.Should().BeEmpty();
        _repo.Added.Should().HaveCount(1); // only the seeded user
        _email.SentCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ExistingUsername_ShouldFailFast_WithoutCreatingIdentityUser()
    {
        await _repo.AddAsync(ExistingUser(username: "newuser"));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.Error.Should().Be(RulesErrors.UsernameMustBeUnique);
        _identity.CreatedUsers.Should().BeEmpty();
        _repo.Added.Should().HaveCount(1); // only the seeded user
    }

    [Fact]
    public async Task Handle_InvalidEmail_ShouldFail_BeforeIdentity()
    {
        var result = await _handler.Handle(Command(email: "not-an-email"), CancellationToken.None);

        result.Error.Should().Be(EmailErrors.InvalidFormat);
        _identity.CreatedUsers.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_EmailSendFailure_ShouldStillSucceed_AndAuditTheFailure()
    {
        _email.FailAll = true;

        var result = await _handler.Handle(Command(), CancellationToken.None);

        // The account exists; reporting failure would make a retry collide.
        result.IsSuccess.Should().BeTrue();
        _repo.Added.Should().ContainSingle();
        _audit.Entries.Should().Contain(e => e.Action == AuditActions.UserRegistered && !e.Succeeded);
    }

    private RegisterUserCommandHandler Handler(string deliveryMode) => new(
        _repo,
        _uow,
        _identity,
        _email,
        _audit,
        _http,
        Options.Create(new ApiSettings { BaseUrl = "https://localhost:7163" }),
        Options.Create(new EmailSettings { DeliveryMode = deliveryMode }));

    [Theory]
    [InlineData("Console")]
    [InlineData("Log")]
    [InlineData("Demo")]
    public async Task Handle_NonSmtpDelivery_ShouldConfirmAccount_WithoutSendingEmail(string deliveryMode)
    {
        // Non-SMTP modes cannot deliver a link to an inbox, so the account
        // must be usable right away.
        var result = await Handler(deliveryMode).Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repo.Added.Should().ContainSingle();
        _repo.Added[0].IsEmailConfirmed.Should().BeTrue();
        _repo.Updated.Should().ContainSingle();
        _email.SentCount.Should().Be(0);
        _audit.Entries.Should().Contain(e => e.Action == AuditActions.UserConfirmEmail && e.Succeeded);
    }

    [Fact]
    public async Task Handle_SmtpDelivery_ShouldKeepAccountUnconfirmed_UntilTheLinkIsClicked()
    {
        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repo.Added.Should().ContainSingle();
        _repo.Added[0].IsEmailConfirmed.Should().BeFalse();
        _repo.Updated.Should().BeEmpty();
        _email.SentCount.Should().Be(1);
        _audit.Entries.Should().NotContain(e => e.Action == AuditActions.UserConfirmEmail);
    }
}
