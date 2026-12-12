using Application.Features.Users.Authorization;
using Application.Features.Users.Services;
using Domain.Users;
using Domain.Users.Errors;

namespace Application.Features.Users.Commands.Admin.Deactivate
{
    public sealed class DeactivateUserCommandHandler : IRequestHandler<DeactivateUserCommand, Result>
    {
        private readonly IUserRepository _users;
        private readonly IUnitOfWork _uow;
        private readonly ITokenService _tokens;
        private readonly IAuditService _audit;

        public DeactivateUserCommandHandler(
            IUserRepository users, IUnitOfWork uow,
            ITokenService tokens, IAuditService audit)
        {
            _users = users; _uow = uow; _tokens = tokens; _audit = audit;
        }

        public async Task<Result> Handle(DeactivateUserCommand command, CancellationToken ct)
        {
            var actor = await _users.GetByIdAsync(command.ActorId, ct);
            if (actor is null) return Result.Failure(UserErrors.NotFound);

            var user = await _users.GetByIdAsync(command.UserId, ct);
            if (user is null) return Result.Failure(UserErrors.NotFound);

            var access = await UserAdministrationPolicy.EnsureCanManageAccountAsync(
                actor, user, _audit, AuditActions.UserDeactivated, ct);
            if (access.IsFailure) return access;

            var result = user.Deactivate(command.Reason);
            if (result.IsFailure) return result;

            _users.Update(user);
            await _uow.CompleteAsync(ct);

            // A deactivated account must not be able to mint new access tokens.
            await _tokens.RevokeRefreshTokenAsync(user.IdentityId, ct);

            await _audit.LogAsync(new AuditEntry(
                ActorId: command.ActorId, Action: AuditActions.UserDeactivated,
                EntityType: nameof(User), EntityId: user.Id,
                IpAddress: null, Succeeded: true), ct);

            return Result.Success();
        }
    }
}
