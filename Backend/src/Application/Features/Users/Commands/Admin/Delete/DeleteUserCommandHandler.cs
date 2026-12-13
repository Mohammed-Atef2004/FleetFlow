using Application.Features.Users.Authorization;
using Application.Features.Users.Services;
using Domain.Users;
using Domain.Users.Errors;

namespace Application.Features.Users.Commands.Admin.Delete
{
    public sealed class DeleteUserCommandHandler : IRequestHandler<DeleteUserCommand, Result>
    {
        private readonly IUserRepository _users;
        private readonly IUnitOfWork _uow;
        private readonly ITokenService _tokens;
        private readonly IAuditService _audit;

        public DeleteUserCommandHandler(
            IUserRepository users, IUnitOfWork uow,
            ITokenService tokens, IAuditService audit)
        {
            _users = users; _uow = uow; _tokens = tokens; _audit = audit;
        }

        public async Task<Result> Handle(DeleteUserCommand command, CancellationToken ct)
        {
            var actor = await _users.GetByIdAsync(command.ActorId, ct);
            if (actor is null) return Result.Failure(UserErrors.NotFound);

            var user = await _users.GetByIdAsync(command.UserId, ct);
            if (user is null) return Result.Failure(UserErrors.NotFound);

            var access = await UserAdministrationPolicy.EnsureCanManageAccountAsync(
                actor, user, _audit, AuditActions.UserDeleted, ct);
            if (access.IsFailure) return access;

            var result = user.Delete(command.Reason);
            if (result.IsFailure) return result;

            _users.Delete(user);
            await _uow.CompleteAsync(ct);

            // A deleted account must not be able to mint new access tokens.
            await _tokens.RevokeRefreshTokenAsync(user.IdentityId, ct);

            await _audit.LogAsync(new AuditEntry(
                ActorId: command.ActorId, Action: AuditActions.UserDeleted,
                EntityType: nameof(User), EntityId: user.Id,
                IpAddress: null, Succeeded: true), ct);

            return Result.Success();
        }
    }
}
