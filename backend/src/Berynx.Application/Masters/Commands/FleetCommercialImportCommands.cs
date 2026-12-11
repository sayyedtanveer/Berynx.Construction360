using Berynx.Application.Common;
using Berynx.Application.Masters.Queries;

namespace Berynx.Application.Masters.Commands;

public sealed record CreateVehicleCommand(VehicleWrite Request);
public sealed record UpdateVehicleCommand(Guid VehicleId, VehicleWrite Request);
public sealed record DeactivateVehicleCommand(Guid VehicleId, long Version);
public sealed record CreateDriverCommand(DriverWrite Request);
public sealed record UpdateDriverCommand(Guid DriverId, DriverWrite Request);
public sealed record DeactivateDriverCommand(Guid DriverId, long Version);
public sealed record CreateEquipmentCommand(EquipmentWrite Request);
public sealed record UpdateEquipmentCommand(Guid EquipmentId, EquipmentWrite Request);
public sealed record DeactivateEquipmentCommand(Guid EquipmentId, long Version);
public sealed record RefreshFleetExpiryNotificationsCommand(int? Days);
public sealed record RequestFleetOverrideCommand(Guid VehicleId, CreditOverrideWrite Request);
public sealed record CreateUnitCommand(UnitWrite Request);
public sealed record UpdateUnitCommand(string UnitCode, UnitWrite Request);
public sealed record DeactivateUnitCommand(string UnitCode, long Version);
public sealed record CreateConversionCommand(ConversionWrite Request);
public sealed record DeactivateConversionCommand(Guid ConversionId, long Version);
public sealed record CreatePaymentTermCommand(PaymentTermWrite Request);
public sealed record DeactivatePaymentTermCommand(Guid PaymentTermId, long Version);
public sealed record CreateChargeTypeCommand(ChargeTypeWrite Request);
public sealed record DeactivateChargeTypeCommand(Guid ChargeTypeId, long Version);
public sealed record ReplaceOnboardingAccountsCommand(long Version, OnboardingAccountWrite[] Accounts);
public sealed record ExportProductEditsCommand(string? Search);
public sealed record ExportPaymentTermEditsCommand(string? Search);
public sealed record PreviewImportCommand(string EntityType, ImportUploadFile File);
public sealed record ConfirmImportCommand(Guid BatchId, ConfirmImportWrite Request);
public sealed record UndoImportCommand(Guid BatchId);

public sealed class FleetCommercialImportCommandHandlers(IMasterService masters, IMastersWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(CreateVehicleCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreateVehicle(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdateVehicleCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpdateVehicle(user, command.VehicleId, command.Request, ct);
    }

    public async Task Handle(DeactivateVehicleCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateVehicle(user, command.VehicleId, command.Version, ct);
    }

    public async Task<ApplicationResult> Handle(CreateDriverCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreateDriver(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdateDriverCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpdateDriver(user, command.DriverId, command.Request, ct);
    }

    public async Task Handle(DeactivateDriverCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateDriver(user, command.DriverId, command.Version, ct);
    }

    public async Task<ApplicationResult> Handle(CreateEquipmentCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreateEquipment(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdateEquipmentCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpdateEquipment(user, command.EquipmentId, command.Request, ct);
    }

    public async Task Handle(DeactivateEquipmentCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateEquipment(user, command.EquipmentId, command.Version, ct);
    }

    public async Task<object> Handle(RefreshFleetExpiryNotificationsCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.RefreshFleetExpiryNotifications(user, command.Days, ct);
    }

    public async Task<ApplicationResult> Handle(RequestFleetOverrideCommand command, CancellationToken ct)
    {
        var user = await masters.Require("fleet.override", ct);
        await masters.RequireTenantWide(user, "fleet.override", ct);
        return await writeStore.RequestFleetOverride(user, command.VehicleId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CreateUnitCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreateUnit(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdateUnitCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpdateUnit(user, command.UnitCode, command.Request, ct);
    }

    public async Task Handle(DeactivateUnitCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateUnit(user, command.UnitCode, command.Version, ct);
    }

    public async Task<ApplicationResult> Handle(CreateConversionCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.CreateConversion(user, command.Request, ct);
    }

    public async Task Handle(DeactivateConversionCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateConversion(user, command.ConversionId, command.Version, ct);
    }

    public async Task<object> Handle(CreatePaymentTermCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreatePaymentTerm(user, command.Request, ct);
    }

    public async Task Handle(DeactivatePaymentTermCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivatePaymentTerm(user, command.PaymentTermId, command.Version, ct);
    }

    public async Task<object> Handle(CreateChargeTypeCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreateChargeType(user, command.Request, ct);
    }

    public async Task Handle(DeactivateChargeTypeCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateChargeType(user, command.ChargeTypeId, command.Version, ct);
    }

    public async Task Handle(ReplaceOnboardingAccountsCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        await writeStore.ReplaceOnboardingAccounts(user, command.Version, command.Accounts, ct);
    }

    public async Task<ImportTemplateFile> Handle(ExportProductEditsCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.import", ct);
        await masters.RequireTenantWide(user, "masters.import", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        var rows = await writeStore.ExportProductEdits(user, command.Search, ct);
        return MasterImportTemplateWorkbook.ProductEdits(rows);
    }

    public async Task<object> Handle(PreviewImportCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.import", ct);
        await masters.RequireTenantWide(user, "masters.import", ct);
        return await writeStore.PreviewImport(user, command.EntityType, command.File, ct);
    }

    public async Task<ImportTemplateFile> Handle(ExportPaymentTermEditsCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.import", ct);
        await masters.RequireTenantWide(user, "masters.import", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        var rows = await writeStore.ExportPaymentTermEdits(user, command.Search, ct);
        return MasterImportTemplateWorkbook.PaymentTermEdits(rows);
    }

    public async Task<object> Handle(ConfirmImportCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.import", ct);
        await masters.RequireTenantWide(user, "masters.import", ct);
        return await writeStore.ConfirmImport(user, command.BatchId, command.Request, ct);
    }

    public async Task<object> Handle(UndoImportCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.import", ct);
        await masters.RequireTenantWide(user, "masters.import", ct);
        return await writeStore.UndoImport(user, command.BatchId, ct);
    }
}
