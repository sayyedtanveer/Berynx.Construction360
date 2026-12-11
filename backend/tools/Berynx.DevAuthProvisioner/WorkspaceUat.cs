using System.Data;
using System.Text.Json;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

internal static class WorkspaceUat
{
    private const string Actor = "local-development-uat-provisioner";
    private const string TenantAdminEmail = "client.uat@berynx.local";

    private sealed record Fixture(string Email, string Role, string[] Permissions, bool BranchScoped = false);

    private static readonly Fixture[] Fixtures =
    [
        new("sales.manager@berynx.local", "UAT Sales", ["masters.view", "masters.create", "masters.edit",
            "m04.enquiries.view", "m04.enquiries.create", "m04.enquiries.edit", "m04.enquiries.assign",
            "m05.quotations.view", "m05.quotations.create", "m05.quotations.edit", "m05.quotations.issue",
            "m06.orders.view", "m06.orders.create", "m06.orders.edit", "m06.orders.confirm", "m06.orders.print",
            "m17.catalogue.manage", "m17.consent.view", "m17.consent.manage", "approvals.view", "approvals.create"]),
        new("procurement.manager@berynx.local", "UAT Procurement", ["masters.view", "m06.orders.view",
            "m07.purchase_orders.view", "m07.purchase_orders.create", "m07.purchase_orders.submit", "m07.purchase_orders.send",
            "m07.goods_receipts.view", "m07.goods_receipts.create", "m07.goods_receipts.post",
            "m07.goods_receipts.direct_site", "global.view_cost", "approvals.view", "approvals.create"]),
        new("fleet.manager@berynx.local", "UAT Dispatch", ["masters.view", "m06.orders.view", "m06.orders.schedule",
            "m07.purchase_orders.view", "m08.dispatch.view", "m08.pours.schedule", "m08.trips.plan",
            "m08.trips.update", "m08.trips.supplier_transport", "m09.challans.view"]),
        new("billing.uat@berynx.local", "UAT Billing and collections", ["masters.view", "m06.orders.view",
            "m09.challans.view", "m10.invoices.view", "m10.invoices.create", "m10.invoices.post", "m11.receipts.view",
            "m11.receipts.create", "m11.receipts.post", "m11.receipts.reconcile", "m11.collections.manage",
            "m14.expenses.view", "m14.expenses.create", "approvals.view", "approvals.create"]),
        new("accountant@berynx.local", "UAT Finance viewer", ["m07.purchase_orders.view", "m07.supplier_payments.view",
            "m10.invoices.view", "m11.receipts.view", "m12.accounts.view", "m12.vouchers.view", "m12.reports.view",
            "m13.gst.view", "m14.expenses.view", "m15.dashboard.view", "m16.reports.view"]),
        new("finance.controller@berynx.local", "UAT Finance controller", ["masters.view", "m07.purchase_orders.view",
            "m07.purchase_orders.approve", "m07.supplier_invoices.post", "m07.supplier_invoices.reverse",
            "m07.supplier_payments.view", "m07.supplier_payments.post", "m07.supplier_payments.reverse",
            "m07.supplier_payments.configure", "m10.invoices.view", "m11.receipts.view", "m11.receipts.writeoff",
            "m12.accounts.view", "m12.accounts.manage", "m12.vouchers.view", "m12.vouchers.post",
            "m12.reports.view", "m12.mappings.manage", "m12.periods.manage", "m13.gst.view", "m13.gst.export",
            "m13.exceptions.review", "m14.expenses.view", "m14.expenses.post", "m14.categories.manage",
            "m15.dashboard.view", "m16.reports.view", "m16.reports.export", "m18.import.view", "m18.import.manage",
            "opening.view", "opening.edit", "global.view_cost", "approvals.view", "approvals.create", "approvals.approve"]),
        new("quality.uat@berynx.local", "UAT Quality and evidence reviewer", ["masters.view", "m08.dispatch.view",
            "m08.evidence.review", "m09.challans.view", "m19.criteria.view", "m19.criteria.manage",
            "m19.samples.view", "m19.samples.create", "m19.samples.result", "m19.disputes.view",
            "m19.disputes.create", "m19.disputes.update", "m19.disputes.resolve", "m19.reports.view"]),
        new("read.only@berynx.local", "UAT Branch reader", ["m06.orders.view", "m08.dispatch.view",
            "m09.challans.view", "m15.dashboard.view", "m16.reports.view"], BranchScoped: true)
    ];

    internal static void PrintManifest() => Console.WriteLine(JsonSerializer.Serialize(Fixtures));

    internal static async Task<int> Provision(BerynxDbContext db, UserManager<M02IdentityUser> identities,
        Tenant tenant, Setup setup)
    {
        if (!Console.IsInputRedirected)
            throw new InvalidOperationException("Supply the private fixture credentials through redirected input.");

        var passwords = JsonSerializer.Deserialize<Dictionary<string, string>>(await Console.In.ReadToEndAsync());
        if (passwords is null || passwords.Count != Fixtures.Length || Fixtures.Any(fixture =>
                !passwords.TryGetValue(fixture.Email, out var password) || password.Length < 16))
            throw new InvalidOperationException("A generated password is required for each approved UAT fixture.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var tenantId = tenant.TenantId;
        if (tenant.Name != "Local Client UAT" || !await db.Set<M02User>().AnyAsync(member =>
                member.TenantId == tenantId && member.Email == TenantAdminEmail && member.Status == "Active"))
            throw new InvalidOperationException("The requested tenant is not the approved Local Client UAT workspace.");

        var branch = setup.Branches.OrderBy(item => item.Id).FirstOrDefault();
        if (branch is null)
            throw new InvalidOperationException("Configure a branch before provisioning the restricted UAT role.");

        var expectedPermissions = Fixtures.SelectMany(fixture => fixture.Permissions).Distinct().ToArray();
        var permissions = await db.Set<M02PermissionCatalog>().Where(permission =>
            expectedPermissions.Contains(permission.PermissionCode)).Select(permission => permission.PermissionCode).ToArrayAsync();
        var missing = expectedPermissions.Except(permissions, StringComparer.Ordinal).ToArray();
        if (missing.Length > 0)
            throw new InvalidOperationException($"The permission catalogue is missing {string.Join(", ", missing)}.");

        var roleKeys = Fixtures.Select(fixture => RoleKey(fixture.Email)).ToArray();
        var fixtureEmails = Fixtures.Select(fixture => fixture.Email).ToArray();
        var currentRoles = await db.Set<M02Role>().Where(role => roleKeys.Contains(role.RoleKey)).ToListAsync();
        var members = await db.Set<M02User>().Where(member => member.Email != null &&
            fixtureEmails.Contains(member.Email)).ToListAsync();
        var seatsUsed = await db.Set<M02User>().LongCountAsync(member => member.Status == "Active" || member.Status == "Invited");
        if (seatsUsed + Fixtures.Length - members.Count > setup.Limits.Users)
            throw new InvalidOperationException("The existing subscription has insufficient seats for the requested fixtures.");

        var results = new List<object>(Fixtures.Length);
        foreach (var fixture in Fixtures)
        {
            var identity = await identities.FindByEmailAsync(fixture.Email);
            var member = members.SingleOrDefault(candidate => candidate.Email == fixture.Email);
            var role = currentRoles.SingleOrDefault(candidate => candidate.RoleKey == RoleKey(fixture.Email));
            var scopeType = fixture.BranchScoped ? "Branch" : "All";
            Guid? branchId = fixture.BranchScoped ? branch.Id : null;
            if (identity is not null || member is not null || role is not null)
            {
                if (identity is null || member is null || role is null || member.IdentityUserId != identity.Id ||
                    !identity.EmailConfirmed || member.Status != "Active" || role.IsSystem ||
                    !await MatchesExisting(db, member.UserId, role.RoleId, scopeType, branchId, fixture.Permissions))
                    throw new InvalidOperationException($"Existing setup for {fixture.Email} differs from the approved fixture.");
                results.Add(new { fixture.Email, fixture.Role, Scope = scopeType, Created = false });
                continue;
            }

            var now = DateTimeOffset.UtcNow;
            identity = new M02IdentityUser { Email = fixture.Email, UserName = fixture.Email,
                EmailConfirmed = true, LockoutEnabled = true };
            var created = await identities.CreateAsync(identity, passwords[fixture.Email]);
            if (!created.Succeeded)
                throw new InvalidOperationException($"Identity could not create {fixture.Email}: " +
                    string.Join(", ", created.Errors.Select(error => error.Code)));

            role = new M02Role { TenantId = tenantId, RoleId = Guid.NewGuid(), RoleKey = RoleKey(fixture.Email),
                Name = fixture.Role, Description = "Approved local Phase 1 test account." };
            member = new M02User { TenantId = tenantId, UserId = Guid.NewGuid(), Email = fixture.Email,
                IdentityUserId = identity.Id, ProviderSubject = identity.Id.ToString("D"), DisplayName = fixture.Role,
                Status = "Active", AcceptedAt = now, InvitationAvailableAt = now };
            db.AddRange(role, member, new M02UserRole { TenantId = tenantId, AssignmentId = Guid.NewGuid(),
                UserId = member.UserId, RoleId = role.RoleId, ScopeType = scopeType, ScopeId = branchId,
                AssignedAt = now, AssignedBy = Actor });
            db.AddRange(fixture.Permissions.Select(permission => new M02RolePermission
                { TenantId = tenantId, RoleId = role.RoleId, PermissionCode = permission }));
            db.Add(new M02AuditEvent { TenantId = tenantId, EventId = Guid.NewGuid(), ActorSubject = Actor,
                Action = "Development UAT account provisioned", EntityType = "User", EntityId = member.UserId,
                After = JsonSerializer.Serialize(new { fixture.Email, fixture.Role, scopeType, permissions = fixture.Permissions }),
                Reason = "Owner-approved Local Client UAT persona", At = now });
            await db.SaveChangesAsync();
            results.Add(new { fixture.Email, fixture.Role, Scope = scopeType, Created = true });
        }

        await transaction.CommitAsync();
        Console.WriteLine(JsonSerializer.Serialize(results));
        return 0;
    }

    private static string RoleKey(string email) => "dev-uat-" + email.Split('@')[0].Replace('.', '-');

    private static async Task<bool> MatchesExisting(BerynxDbContext db, Guid userId, Guid roleId,
        string scopeType, Guid? scopeId, string[] permissions)
    {
        var grants = await db.Set<M02UserRole>().Where(assignment => assignment.UserId == userId).ToArrayAsync();
        if (grants.Length != 1 || grants[0].RoleId != roleId || grants[0].ScopeType != scopeType ||
            grants[0].ScopeId != scopeId)
            return false;

        var actual = await db.Set<M02RolePermission>().Where(permission => permission.RoleId == roleId)
            .Select(permission => permission.PermissionCode).ToArrayAsync();
        return actual.ToHashSet(StringComparer.Ordinal).SetEquals(permissions);
    }
}
