using Berynx.Api.IdentityAccess;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Api.Onboarding;

public sealed class PlatformFirstInvitationService(
    BerynxDbContext db, IConfiguration config, IWebHostEnvironment environment, M02InviteTokenService tokens)
{
    public async Task<IResult> Get(Guid id, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var member = await FirstAdmin(db, id, ct);
        if (member is null)
        {
            var activeAdministratorEmails = await db.Database.SqlQuery<string>($"""
                SELECT DISTINCT u."Email" AS "Value"
                FROM m02_user u
                JOIN m02_user_role a ON (a."TenantId", a."UserId") = (u."TenantId", u."UserId")
                JOIN m02_role r ON (r."TenantId", r."RoleId") = (a."TenantId", a."RoleId")
                WHERE u."TenantId" = {id} AND u."Status" = 'Active' AND u."Email" IS NOT NULL
                    AND r."IsSystem" AND r."RoleKey" = 'TenantAdmin'
                ORDER BY "Value"
                """).ToListAsync(ct);
            return Results.Ok(new { status = "No invitation record", activeAdministratorEmails });
        }
        var pending = member.Status == "Invited";
        var localLinkIssued = pending && member.InvitationDeliveredAt is null &&
            await db.Database.SqlQuery<bool>($"""
                SELECT EXISTS (SELECT 1 FROM onboarding_invitation
                    WHERE tenant_id={id} AND delivery_id={member.InvitationDeliveryId}
                        AND delivered_at IS NOT NULL) AS "Value"
                """).SingleAsync(ct);
        var status = !pending ? member.Status : member.InviteExpiresAt <= DateTimeOffset.UtcNow ? "Expired"
            : member.InvitationDeliveredAt.HasValue ? "Sent" : localLinkIssued ? "Local link issued" : "Queued";
        return Results.Ok(new { member.Email, status, canResend = pending,
            canCopy = pending && LocalCopyAllowed(http, config, environment) });
    }

    public async Task<IResult> Change(Guid id, string action, HttpContext http, CancellationToken ct)
    {
        if (action is not ("resend" or "copy")) return Results.NotFound();
        if (action == "copy" && !LocalCopyAllowed(http, config, environment)) return Results.Forbid();
        http.Response.Headers.CacheControl = "no-store";
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var member = await FirstAdmin(db, id, ct);
        if (member is not { Status: "Invited", IdentityUserId: Guid identity, Email: string email })
            return Results.Conflict(new { detail = "There is no pending first-admin invitation." });
        if (!await db.Set<Tenant>().IgnoreQueryFilters().AnyAsync(t => t.TenantId == id &&
                (t.Status == "Active" || t.Status == "Trial"), ct))
            return Results.Conflict(new { detail = "The workspace must be active or on trial." });
        var delivery = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var count = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE onboarding_invitation SET delivery_id={delivery}, available_at={now},
                delivered_at={((DateTimeOffset?)(action == "copy" ? now : null))}, attempts=0
            WHERE tenant_id={id} AND email={email} AND role='TenantAdmin'
            """, ct);
        if (count != 1) return Results.Conflict(new { detail = "The first-admin delivery record is unavailable." });
        var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE m02_user SET "InvitationDeliveryId"={delivery}, "InviteExpiresAt"={now.AddHours(72)},
                "InvitationDeliveredAt"=NULL, "InvitationAvailableAt"={now}, "Version"="Version"+1
            WHERE "TenantId"={id} AND "UserId"={member.UserId} AND "Status"='Invited'
                AND "Version"={member.Version}
            """, ct);
        if (updated != 1) return Results.Conflict(new { detail = "The invitation changed. Refresh and try again." });
        var url = action == "copy" ? tokens.CreateLocalUrl(new(identity, id, member.UserId, delivery), email) : null;
        await tx.CommitAsync(ct);
        return Results.Ok(new { activationUrl = url });
    }

    private static bool LocalCopyAllowed(HttpContext http, IConfiguration config, IWebHostEnvironment environment) =>
        environment.IsDevelopment() && config.GetValue<bool>("Onboarding:EnableLocalInvitationCopy") &&
        http.Connection.RemoteIpAddress is { } address && System.Net.IPAddress.IsLoopback(address) &&
        http.Request.Host.Host is "localhost" or "127.0.0.1" or "::1";

    private static Task<M02User?> FirstAdmin(BerynxDbContext db, Guid id, CancellationToken ct) =>
        db.Set<M02User>().FromSqlInterpolated($"""
            SELECT u.* FROM m02_user u
            JOIN onboarding_invitation i ON i.tenant_id=u."TenantId" AND i.email=u."Email"
            WHERE i.tenant_id={id} AND i.role='TenantAdmin'
            """).IgnoreQueryFilters().OrderBy(x => x.InvitationAvailableAt).ThenBy(x => x.UserId)
            .FirstOrDefaultAsync(ct);
}
