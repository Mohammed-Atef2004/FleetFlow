using Application.Features.Users;
using Application.Features.Users.Commands.Admin.ChangeRole;
using Application.Tests.Fakes;
using Domain.Users;
using Domain.Users.Errors;
using Domain.Users.ValueObjects;
using FluentAssertions;

namespace Application.Tests.Features.Users.Commands.Admin.ChangeRole;

/// <summary>
/// Use-case tests for ChangeRoleCommandHandler: the domain transition is
/// validated before the identity role store is touched, the identity roles are
/// kept in sync, and a failed sync leaves both stores on the old role.
/// </summary>
public class ChangeRoleCommandHandlerTests
{
    private readonly FakeUserRepository _repo = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeIdentityService _identity = new();
    private readonly FakeAuditService _audit = new();
    private readonly ChangeRoleCommandHandler _handler;
    private readonly User _user;
    private readonly User _actor;

    public ChangeRoleCommandHandlerTests()
    {
        _handler = new ChangeRoleCommandHandler(_repo, _uow, _identity, _audit);

        _user = User.Create(
            "identity-1",
            Domain.Users.ValueObjects.Email.Create("user@example.com").Value,
            Username.Create("username").Value,
            "John", "Doe", false, false,
            UserRole.Customer).Value;

        _actor = User.Create(
            "identity-actor",
            Domain.Users.ValueObjects.Email.Create("actor@example.com").Value,
            Username.Create("actorname").Value,
            "System", "Owner", false, false,
            UserRole.SuperAdmin).Value;
    }

    private ChangeRoleCommand Command(UserRole newRole)
        => new(_user.Id, _actor.Id, newRole);

    private async Task SeedUsersAsync()
    {
        await _repo.AddAsync(_actor);
        await _repo.AddAsync(_user);
    }

    [Fact]
    public async Task Handle_ValidChange_ShouldSyncIdentity_AndAudit()
    {
        await SeedUsersAsync();
        var command = Command(UserRole.Dispatcher);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _user.Role.Should().Be(UserRole.Dispatcher);

        _identity.AssignedRoles.Should().ContainSingle()
            .Which.Should().Be(("identity-1", UserRole.Dispatcher));
        _identity.RemovedRoles.Should().ContainSingle()
            .Which.Should().Be(("identity-1", UserRole.Customer));

        _repo.Updated.Should().ContainSingle();
        _audit.Entries.Should().ContainSingle(e =>
            e.Action == AuditActions.UserChangeRole
            && e.Succeeded
            && e.ActorId == command.ActorId);
    }

    [Fact]
    public async Task Handle_SameRole_ShouldFail_WithoutTouchingIdentity()
    {
        await SeedUsersAsync();

        var result = await _handler.Handle(Command(UserRole.Customer), CancellationToken.None);

        result.Error.Should().Be(UserErrors.RoleAlreadyAssigned);
        _identity.AssignedRoles.Should().BeEmpty();
        _identity.RemovedRoles.Should().BeEmpty();
        _repo.Updated.Should().BeEmpty();
        _audit.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_SuperAdminRole_ShouldFail_WithoutTouchingIdentity()
    {
        await SeedUsersAsync();

        var result = await _handler.Handle(Command(UserRole.SuperAdmin), CancellationToken.None);

        result.Error.Should().Be(UserErrors.AdminAccountManagementForbidden);
        _user.Role.Should().Be(UserRole.Customer);
        _identity.AssignedRoles.Should().BeEmpty();
        _identity.RemovedRoles.Should().BeEmpty();
        _repo.Updated.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_DeactivatedUser_ShouldFail_WithoutTouchingIdentity()
    {
        _user.Deactivate("policy violation");
        await SeedUsersAsync();

        var result = await _handler.Handle(Command(UserRole.Dispatcher), CancellationToken.None);

        result.Error.Should().Be(UserErrors.Deactivated);
        _user.Role.Should().Be(UserRole.Customer);
        _identity.AssignedRoles.Should().BeEmpty();
        _repo.Updated.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_IdentityAssignFailure_ShouldFail_WithoutTouchingDomain()
    {
        await SeedUsersAsync();
        _identity.FailAssignRole = true;

        var result = await _handler.Handle(Command(UserRole.Dispatcher), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        _user.Role.Should().Be(UserRole.Customer);
        _identity.RemovedRoles.Should().BeEmpty();
        _repo.Updated.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_IdentityRemoveFailure_ShouldRollBackNewRole_AndNotPersist()
    {
        await SeedUsersAsync();
        _identity.FailRemoveRole = true;

        var result = await _handler.Handle(Command(UserRole.Dispatcher), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        _user.Role.Should().Be(UserRole.Customer);
        _repo.Updated.Should().BeEmpty();
        _audit.Entries.Should().BeEmpty();

        // The old role removal failed, then the handler rolled the new
        // assignment back — both attempts are visible on the fake.
        _identity.AssignedRoles.Should().ContainSingle()
            .Which.Should().Be(("identity-1", UserRole.Dispatcher));
        _identity.RemovedRoles.Should().HaveCount(2);
        _identity.RemovedRoles[0].Should().Be(("identity-1", UserRole.Customer));
        _identity.RemovedRoles[1].Should().Be(("identity-1", UserRole.Dispatcher));
    }

    [Fact]
    public async Task Handle_UnknownUser_ShouldFail_WithoutIdentityCalls()
    {
        var result = await _handler.Handle(
            new ChangeRoleCommand(Guid.NewGuid(), Guid.NewGuid(), UserRole.Dispatcher),
            CancellationToken.None);

        result.Error.Should().Be(UserErrors.NotFound);
        _identity.AssignedRoles.Should().BeEmpty();
        _identity.RemovedRoles.Should().BeEmpty();
    }
}
