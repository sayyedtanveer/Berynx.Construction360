using System.ComponentModel.DataAnnotations;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.IdentityAccess.Commands;

public sealed record CreateRoleCommand(RoleWrite Request);
public sealed record CloneRoleCommand(Guid SourceRoleId, RoleWrite Request);
public sealed record UpdateRoleCommand(Guid RoleId, RoleWrite Request);
public sealed record DeleteRoleCommand(Guid RoleId, long Version);

public sealed class CreateRoleHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<RoleVersionResult> Handle(CreateRoleCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "roles.create", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        RoleValidation.Validate(command.Request);
        return await writeStore.CreateRole(tenant.TenantId, current, command.Request, ct);
    }
}

public sealed class CloneRoleHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<RoleVersionResult> Handle(CloneRoleCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "roles.create", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        return await writeStore.CloneRole(tenant.TenantId, current, command.SourceRoleId, command.Request, ct);
    }
}

public sealed class UpdateRoleHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<RoleVersionResult> Handle(UpdateRoleCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "roles.edit", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        RoleValidation.Validate(command.Request);
        return await writeStore.UpdateRole(tenant.TenantId, current, command.RoleId, command.Request, ct);
    }
}

public sealed class DeleteRoleHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task Handle(DeleteRoleCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "roles.cancel", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        await writeStore.DeleteRole(tenant.TenantId, current, command.RoleId, command.Version, ct);
    }
}

internal static class RoleValidation
{
    internal static void Validate(RoleWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 100 ||
            request.Description?.Length > 500 || request.Permissions is null)
            throw new ValidationException("Enter a role name, description and permissions.");
        foreach (var permission in request.Permissions)
            M02Rules.ValidatePermission(permission);
    }
}
