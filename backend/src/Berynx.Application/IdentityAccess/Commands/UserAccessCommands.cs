using System.ComponentModel.DataAnnotations;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.IdentityAccess.Commands;

public sealed record InviteUserCommand(InviteRequest Request);
public sealed record ResendInvitationCommand(Guid UserId);
public sealed record UpdateUserRolesCommand(Guid UserId, UserRolesRequest Request);
public sealed record RevokeInvitationCommand(Guid UserId);
public sealed record DeactivateUserCommand(Guid UserId, UserDeactivationRequest Request);
public sealed record ActivateUserCommand(Guid UserId);

public sealed class InviteUserHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<InviteUserResult> Handle(InviteUserCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.create", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        if (command.Request.Roles is null || command.Request.Roles.Length == 0)
            throw new ValidationException("Assign at least one role.");
        var email = string.IsNullOrWhiteSpace(command.Request.Email)
            ? null
            : command.Request.Email.Trim().ToLowerInvariant();
        var mobile = string.IsNullOrWhiteSpace(command.Request.Mobile)
            ? null
            : command.Request.Mobile.Trim();
        M02Rules.ValidateInvitation(email, mobile, command.Request.Roles.Select(x => x.RoleKey).ToArray());
        if (email is null)
            throw new ValidationException(
                "An email address is required for local password activation. Mobile OTP is not available.");
        if (string.IsNullOrWhiteSpace(command.Request.DisplayName) || command.Request.DisplayName.Trim().Length > 150)
            throw new ValidationException("Enter a name up to 150 characters.");

        var normalized = command.Request with { Email = email, Mobile = mobile };
        return await writeStore.InviteUser(tenant.TenantId, current, normalized, ct);
    }
}

public sealed class ResendInvitationHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task Handle(ResendInvitationCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.edit", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        await writeStore.ResendInvitation(tenant.TenantId, current, command.UserId, ct);
    }
}

public sealed class UpdateUserRolesHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<UserVersionResult> Handle(UpdateUserRolesCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.edit", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        if (command.Request.Roles is null || command.Request.Roles.Length == 0)
            throw new ValidationException("Assign at least one role.");
        var keys = command.Request.Roles.Select(x => $"{x.RoleKey}|{x.ScopeType}|{x.ScopeId}").ToArray();
        if (keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != keys.Length)
            throw new ValidationException("Remove duplicate role scopes.");
        return await writeStore.UpdateUserRoles(tenant.TenantId, current, command.UserId, command.Request, ct);
    }
}

public sealed class RevokeInvitationHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task Handle(RevokeInvitationCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.cancel", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        await writeStore.RevokeInvitation(tenant.TenantId, current, command.UserId, ct);
    }
}

public sealed class DeactivateUserHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task Handle(DeactivateUserCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.edit", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        await writeStore.DeactivateUser(tenant.TenantId, current, command.UserId, command.Request, ct);
    }
}

public sealed class ActivateUserHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task Handle(ActivateUserCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.edit", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        await writeStore.ActivateUser(tenant.TenantId, current, command.UserId, ct);
    }
}
