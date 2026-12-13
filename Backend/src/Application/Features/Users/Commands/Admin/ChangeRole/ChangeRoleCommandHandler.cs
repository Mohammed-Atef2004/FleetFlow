using Application.Features.Users.Authorization;
using Application.Features.Users.Services;
using Domain.Users;
using Domain.Users.Errors;

namespace Application.Features.Users.Commands.Admin.ChangeRole
{
    public sealed class ChangeRoleCommandHandler : IRequestHandler<ChangeRoleCommand, Result>
    {
        private readonly IUserRepository _users;
        private readonly IUnitOfWork _uow;
        private readonly IIdentityService _identity;
        private readonly IAuditService _audit;

        public ChangeRoleCommandHandler(
            IUserRepository users,
            IUnitOfWork uow,
            IIdentityService identity,
            IAuditService audit)
        {
            _users = users; _uow = uow; _identity = identity; _audit = audit;
        }

        public async Task<Result> Handle(ChangeRoleCommand command, CancellationToken ct)
        {
            var actor = await _users.GetByIdAsync(command.ActorId, ct);
            if (actor is null)
                return Result.Failure(UserErrors.NotFound);

            var user = await _users.GetByIdAsync(command.TargetUserId, ct);
            if (user is null) return Result.Failure(UserErrors.NotFound);

            // The persisted actor/target roles are authoritative so a stale
            // Admin token cannot perform a privileged role change.
            var accessResult = await UserAdministrationPolicy.EnsureCanChangeRoleAsync(
                actor, user, command.NewRole, _audit, AuditActions.UserChangeRole, ct);
            if (accessResult.IsFailure)
                return accessResult;

            // Validate the domain transition first: a rejected change must not
            // touch the identity role store at all.
            var checkResult = user.CanChangeRole(command.NewRole);
            if (checkResult.IsFailure) return checkResult;

            var oldRole = user.Role;

            // The refresh-token flow resolves the role from Identity, so the
            // identity role store must follow the domain role.
            var assignResult = await _identity.AssignRoleAsync(user.IdentityId, command.NewRole, ct);
            if (assignResult.IsFailure) return assignResult;

            var removeResult = await _identity.RemoveRoleAsync(user.IdentityId, oldRole, ct);
            if (removeResult.IsFailure)
            {
                // Roll the new assignment back so the user keeps their old role.
                await _identity.RemoveRoleAsync(user.IdentityId, command.NewRole, ct);
                return removeResult;
            }

            var result = user.ChangeRole(command.NewRole);
            if (result.IsFailure) return result; // defensive: CanChangeRole already passed

            _users.Update(user);
            await _uow.CompleteAsync(ct);

            await _audit.LogAsync(new AuditEntry(
                ActorId: command.ActorId, Action: AuditActions.UserChangeRole,
                EntityType: nameof(User), EntityId: user.Id,
                IpAddress: null, Succeeded: true), ct);

            return Result.Success();
        }
    }
}
