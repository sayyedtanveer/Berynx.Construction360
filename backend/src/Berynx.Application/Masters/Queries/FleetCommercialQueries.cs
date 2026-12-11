using System.ComponentModel.DataAnnotations;
using System.Text;

namespace Berynx.Application.Masters.Queries;

public sealed record ListVehiclesQuery(bool IncludeInactive);
public sealed record ListDriversQuery(bool IncludeInactive);
public sealed record ListEquipmentQuery(bool IncludeInactive);
public sealed record GetFleetExpiriesQuery(int? Days);
public sealed record CheckDispatchEligibilityQuery(Guid VehicleId);
public sealed record CheckDriverEligibilityQuery(Guid DriverId);
public sealed record CheckEquipmentEligibilityQuery(Guid EquipmentId);
public sealed record ListUnitsQuery(bool IncludeInactive);
public sealed record ListConversionsQuery(bool IncludeInactive);
public sealed record ListPaymentTermsQuery(bool IncludeInactive);
public sealed record ListChargeTypesQuery(bool IncludeInactive);
public sealed record ListOnboardingAccountsQuery;
public sealed record GetImportTemplateQuery(string EntityType, string? Format = null);
public sealed record ListMasterImportHistoryQuery(string EntityType);
public sealed record ImportTemplateFile(string FileName, byte[] Content, string ContentType);

public sealed class FleetCommercialQueryHandlers(IMasterService masters, IMastersReadStore readStore)
{
    public const string InitialSetupImportType = "initial-setup";
    public const string InitialSetupVersion = "Berynx initial master setup v1";
    public static IReadOnlyList<string> InitialSetupSheetOrder { get; } = Array.AsReadOnly(new[]
    {
        "units", "unit-conversions", "payment-terms", "charge-types", "customers", "suppliers",
        "sites", "products", "contacts", "plants", "transporters", "equipment", "vehicles", "drivers"
    });

    public async Task<object> Handle(ListVehiclesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListVehicles(query.IncludeInactive, ct);
    }

    public async Task<object> Handle(ListDriversQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListDrivers(query.IncludeInactive, ct);
    }

    public async Task<object> Handle(ListEquipmentQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListEquipment(query.IncludeInactive, ct);
    }

    public async Task<FleetExpiryAlertDto[]> Handle(GetFleetExpiriesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.GetFleetExpiries(query.Days, ct);
    }

    public async Task<object> Handle(CheckDispatchEligibilityQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.CheckDispatchEligibility(query.VehicleId, ct);
    }

    public async Task<object> Handle(CheckDriverEligibilityQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.CheckDriverEligibility(query.DriverId, ct);
    }

    public async Task<object> Handle(CheckEquipmentEligibilityQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.CheckEquipmentEligibility(query.EquipmentId, ct);
    }

    public async Task<object> Handle(ListUnitsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListUnits(query.IncludeInactive, ct);
    }

    public async Task<object> Handle(ListConversionsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListConversions(query.IncludeInactive, ct);
    }

    public async Task<object> Handle(ListPaymentTermsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListPaymentTerms(query.IncludeInactive, ct);
    }

    public async Task<object> Handle(ListChargeTypesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListChargeTypes(query.IncludeInactive, ct);
    }

    public async Task<object> Handle(ListOnboardingAccountsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListOnboardingAccounts(ct);
    }

    public async Task<object> Handle(ListMasterImportHistoryQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.import", ct);
        await masters.RequireTenantWide(user, "masters.import", ct);
        if (query.EntityType is "product-edits" or "payment-term-edits")
        {
            await masters.RequireTenantWide(user, "masters.view", ct);
            await masters.RequireTenantWide(user, "masters.edit", ct);
        }
        return await readStore.ListImportHistory(query.EntityType, ct);
    }

    public ImportTemplateFile GetInitialSetupWorkbook()
    {
        var guides = new List<string[]>
        {
            new[] { InitialSetupVersion },
            new[] { "Complete only the sheets you need and keep each column heading." },
            new[] { "Upload the workbook once under Initial setup. Correct any invalid rows before confirming." },
            new[] { "The setup checks each sheet in dependency order. It skips existing records and saves the workbook only if all sheets can be confirmed." },
            new[] { "Configure branches separately in Company Setup. Use the separate opening balance workflow." },
            new[] { "Use the individual edit workbook when updating existing products." },
        };
        foreach (var type in InitialSetupSheetOrder)
        {
            guides.Add([type]);
            guides.AddRange(MasterImportTemplateGuide.Rows(TemplateDefinition(type).FileName));
        }
        return MasterImportTemplateWorkbook.InitialSetup(InitialSetupSheetOrder.Select(type =>
        {
            var (fileName, headers) = TemplateDefinition(type);
            return (type, ExcelHeaders(fileName, headers));
        }), guides);
    }

    public static string[] InitialSetupHeaders(string type)
    {
        var (fileName, headers) = TemplateDefinition(type);
        return ExcelHeaders(fileName, headers);
    }

    public ImportTemplateFile Handle(GetImportTemplateQuery query)
    {
        var (fileName, headers) = TemplateDefinition(query.EntityType);
        return query.Format?.Trim().ToLowerInvariant() switch
        {
            null or "" or "csv" =>
                new ImportTemplateFile(fileName, Encoding.UTF8.GetBytes(headers + Environment.NewLine),
                    "text/csv; charset=utf-8"),
            "xlsx" => new ImportTemplateFile(Path.ChangeExtension(fileName, ".xlsx"),
                MasterImportTemplateWorkbook.Create(ExcelHeaders(fileName, headers), MasterImportTemplateGuide.Rows(fileName)),
                MasterImportTemplateWorkbook.ContentType),
            _ => throw new ValidationException("Choose CSV or Excel (.xlsx) for the template format.")
        };
    }

    private static string[] ExcelHeaders(string fileName, string headers) =>
        (fileName == "sites-template.csv" ? headers.Replace("customerPartyId,branchId", "customer,branch") : headers).Split(',');

    private static (string FileName, string Headers) TemplateDefinition(string type) => type.Trim().ToLowerInvariant() switch
    {
            "customers" or "customer" => ("customers-template.csv", "legalName,tradeName,gstin,pan,customerCategory,city,stateCode,billingAddress,customerGroup,creditLimit,creditDays,creditPolicy,creditStatus"),
            "suppliers" or "supplier" => ("suppliers-template.csv", "legalName,tradeName,gstin,pan,city,stateCode,billingAddress,isMsme,udyamNumber,tdsCategory"),
            "transporters" or "transporter" => ("transporters-template.csv", "legalName,tradeName,gstin,pan,city,stateCode,billingAddress"),
            "sites" or "site" => ("sites-template.csv", "customerPartyId,branchId,name,address,city,stateCode,gstin,latitude,longitude,accessNotes"),
            "products" or "product" => ("products-template.csv", "code,name,category,hsnCode,baseUnitCode,categoryAttributesJson,qualityReference,traceable"),
            "payment-terms" => ("payment-terms-template.csv", "name,dueDays"),
            "units" => ("units-template.csv", "unitCode,name,symbol"),
            "unit-conversions" => ("unit-conversions-template.csv", "fromUnitCode,toUnitCode,factor"),
            "charge-types" => ("charge-types-template.csv", "code,name,hsnCode,defaultSurchargeRate,defaultTaxRatePercent"),
            "contacts" => ("contacts-template.csv", "party,site,name,role,email,mobile"),
            "plants" => ("plants-template.csv", "supplier,branch,name,address,city,stateCode,capacityPerHour,grades"),
            "equipment" => ("equipment-template.csv", "name,equipmentType,pumpType,capacity,capacityUnitCode,owner,insuranceExpiresOn,fitnessExpiresOn"),
            "vehicles" => ("vehicles-template.csv", "registrationNumber,type,capacity,capacityUnitCode,ownership,transporter,insuranceExpiresOn,pucExpiresOn,fitnessExpiresOn"),
            "drivers" => ("drivers-template.csv", "name,mobile,licenceNumber,licenceExpiresOn,vehicleRegistration"),
            _ => throw new ValidationException("Choose a supported master import type.")
    };
}
