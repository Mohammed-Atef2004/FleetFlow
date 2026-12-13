using Application.Features.Users.Authorization;
using Application.Features.Users.Services;
using Domain.Users;
using Domain.Users.Errors;

namespace Application.Features.Users.Commands.Admin.UnlockAccount
{
    public sealed class UnlockAccountCommandHandler : IRequestHandler<UnlockAccountCommand, Result>
    {
        private readonly IUserRepository _users;
        private readonly IUnitOfWork _uow;
        private readonly IAuditService _audit;

        public UnlockAccountCommandHandler(IUserRepository users, IUnitOfWork uow, IAuditService audit)
        {
            _users = users; _uow = uow; _audit = audit;
        }

        public async Task<Result> Handle(UnlockAccountCommand command, CancellationToken ct)
        {
            var actor = await _users.GetByIdAsync(command.ActorId, ct);
            if (actor is null) return Result.Failure(UserErrors.NotFound);

            var user = await _users.GetByIdAsync(command.UserId, ct);
            if (user is null) return Result.Failure(UserErrors.NotFound);

            var access = await UserAdministrationPolicy.EnsureCanManageAccountAsync(
                actor, user, _audit, AuditActions.UserUnlocked, ct);
            if (access.IsFailure) return access;

            var result = user.UnlockAccount();
            if (result.IsFailure) return result;

            _users.Update(user);
            await _uow.CompleteAsync(ct);

            await _audit.LogAsync(new AuditEntry(
                ActorId: command.ActorId, Action: AuditActions.UserUnlocked,
                EntityType: nameof(User), EntityId: user.Id,
                IpAddress: null, Succeeded: true), ct);

            return Result.Success();
        }
    }

}
