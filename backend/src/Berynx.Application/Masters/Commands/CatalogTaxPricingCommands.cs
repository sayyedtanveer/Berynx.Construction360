using Berynx.Application.Common;

namespace Berynx.Application.Masters.Commands;

public sealed record CreatePlantCommand(PlantWrite Request);
public sealed record UpdatePlantCommand(Guid PlantId, PlantWrite Request);
public sealed record DeactivatePlantCommand(Guid PlantId, long Version);
public sealed record CreateProductCommand(ProductWrite Request);
public sealed record UpdateProductCommand(Guid ProductId, ProductWrite Request);
public sealed record DeactivateProductCommand(Guid ProductId, long Version);
public sealed record CreateTaxRateCommand(TaxRateWrite Request);
public sealed record DeactivateTaxRateCommand(Guid TaxRateId, long Version);
public sealed record CreateCategoryTaxOverrideCommand(CategoryTaxOverrideWrite Request);
public sealed record CreatePriceListCommand(PriceListWrite Request);
public sealed record UpdatePriceListCommand(Guid PriceListId, PriceListWrite Request);
public sealed record DeactivatePriceListCommand(Guid PriceListId, long Version);
public sealed record UpsertPriceLineCommand(Guid PriceListId, PriceLineWrite Request);
public sealed record RequestPriceApprovalCommand(PriceApprovalWrite Request);
public sealed record CreateRmcRateCardCommand(RmcRateWrite Request);
public sealed record DeactivateRmcRateCardCommand(Guid RateCardId, long Version);

public sealed class CatalogTaxPricingCommandHandlers(IMasterService masters, IMastersWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(CreatePlantCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireBranch(user, "masters.create", command.Request.BranchId, null, ct);
        return await writeStore.CreatePlant(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdatePlantCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        return await writeStore.UpdatePlant(user, command.PlantId, command.Request, ct);
    }

    public async Task Handle(DeactivatePlantCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await writeStore.DeactivatePlant(user, command.PlantId, command.Version, ct);
    }

    public async Task<ApplicationResult> Handle(CreateProductCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreateProduct(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdateProductCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpdateProduct(user, command.ProductId, command.Request, ct);
    }

    public async Task Handle(DeactivateProductCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateProduct(user, command.ProductId, command.Version, ct);
    }

    public async Task<ApplicationResult> Handle(CreateTaxRateCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.approve", ct);
        await masters.RequireTenantWide(user, "masters.approve", ct);
        return await writeStore.CreateTaxRate(user, command.Request, ct);
    }

    public async Task Handle(DeactivateTaxRateCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateTaxRate(user, command.TaxRateId, command.Version, ct);
    }

    public async Task<ApplicationResult> Handle(CreateCategoryTaxOverrideCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.approve", ct);
        await masters.RequireTenantWide(user, "masters.approve", ct);
        return await writeStore.CreateCategoryTaxOverride(user, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CreatePriceListCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreatePriceList(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdatePriceListCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpdatePriceList(user, command.PriceListId, command.Request, ct);
    }

    public async Task Handle(DeactivatePriceListCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivatePriceList(user, command.PriceListId, command.Version, ct);
    }

    public async Task<object> Handle(UpsertPriceLineCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpsertPriceLine(user, command.PriceListId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(RequestPriceApprovalCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.RequestPriceApproval(user, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CreateRmcRateCardCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.approve", ct);
        await masters.RequireTenantWide(user, "masters.approve", ct);
        return await writeStore.CreateRmcRateCard(user, command.Request, ct);
    }

    public async Task Handle(DeactivateRmcRateCardCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateRmcRateCard(user, command.RateCardId, command.Version, ct);
    }
}
