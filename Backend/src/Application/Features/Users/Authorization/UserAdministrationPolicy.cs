using Domain.Users;
using Application.Features.Users.Services;
using Domain.Users.Errors;

namespace Application.Features.Users.Authorization;

/// <summary>Central rules for protecting privileged accounts in user administration.</summary>
public static class UserAdministrationPolicy
{
    public static bool CanChangeRole(User actor, User target, UserRole newRole)
    {
        if (!CanManageAccount(actor, target))
            return false;

        if (actor.Role == UserRole.SuperAdmin)
            return newRole != UserRole.SuperAdmin;

        return target.Role != UserRole.Admin && newRole != UserRole.Admin && newRole != UserRole.SuperAdmin;
    }

    public static bool CanManageAccount(User actor, User target)
    {
        if (!IsActiveAdministrator(actor) || target.Role == UserRole.SuperAdmin)
            return false;

        return actor.Role == UserRole.SuperAdmin || target.Role != UserRole.Admin;
    }

    public static async Task<Result> EnsureCanManageAccountAsync(
        User actor,
        User target,
        IAuditService audit,
        string action,
        CancellationToken ct)
    {
        if (CanManageAccount(actor, target))
            return Result.Success();

        await audit.LogAsync(new AuditEntry(
            ActorId: actor.Id,
            Action: action,
            EntityType: nameof(User),
            EntityId: target.Id,
            IpAddress: null,
            Succeeded: false,
            FailureReason: "Actor is not permitted to manage this protected account."), ct);

        return Result.Failure(Denied);
    }

    public static async Task<Result> EnsureCanChangeRoleAsync(
        User actor,
        User target,
        UserRole newRole,
        IAuditService audit,
        string action,
        CancellationToken ct)
    {
        if (CanChangeRole(actor, target, newRole))
            return Result.Success();

        await audit.LogAsync(new AuditEntry(
            ActorId: actor.Id,
            Action: action,
            EntityType: nameof(User),
            EntityId: target.Id,
            IpAddress: null,
            Succeeded: false,
            FailureReason: "Actor is not permitted to make this role change."), ct);

        return Result.Failure(Denied);
    }

    private static bool IsActiveAdministrator(User actor) =>
        actor.IsActive && !actor.IsDeleted && actor.Role is UserRole.Admin or UserRole.SuperAdmin;

    public static Error Denied => UserErrors.AdminAccountManagementForbidden;
}
