namespace Berynx.Application.Masters.Queries;

internal static class MasterImportTemplateGuide
{
    private sealed record Field(string Column, bool Required, string Guidance, string Example = "");

    public static IEnumerable<string[]> Rows(string fileName)
    {
        var fields = fileName switch
        {
            "customers-template.csv" => Customers,
            "suppliers-template.csv" => Suppliers,
            "transporters-template.csv" => Transporters,
            "sites-template.csv" => Sites,
            "products-template.csv" => Products,
            "payment-terms-template.csv" => PaymentTerms,
            "units-template.csv" => Units,
            "unit-conversions-template.csv" => UnitConversions,
            "charge-types-template.csv" => ChargeTypes,
            "contacts-template.csv" => Contacts,
            "plants-template.csv" => Plants,
            "equipment-template.csv" => Equipment,
            "vehicles-template.csv" => Vehicles,
            "drivers-template.csv" => Drivers,
            _ => throw new ArgumentOutOfRangeException(nameof(fileName))
        };

        yield return ["How to complete the Data sheet"];
        yield return ["Keep the headers. Enter one record per row on the Data sheet."];
        yield return ["Use text for codes. Use a decimal point for amounts and coordinates."];
        yield return ["Use your own records and configured values. The sample row below is illustrative."];
        yield return ["Upload the saved workbook and review validation errors and duplicates before confirming."];
        yield return ["Field", "Required", "Description and format", "Example"];
        foreach (var field in fields)
            yield return [field.Column, field.Required ? "Yes" : "No", field.Guidance, field.Example];
        yield return ["Example row"];
        yield return fields.Select(field => field.Column).ToArray();
        yield return fields.Select(field => field.Example).ToArray();
    }

    private static readonly Field LegalName = new("legalName", true, "Registered business name, up to 200 characters.");
    private static readonly Field TradeName = new("tradeName", false, "Trading name used with this business.");
    private static readonly Field Gstin = new("gstin", false, "Valid 15-character GSTIN, if registered.");
    private static readonly Field Pan = new("pan", false, "Ten-character PAN. It must match the GSTIN when both are supplied.");
    private static readonly Field City = new("city", false, "Town or city.", "Pune");
    private static readonly Field State = new("stateCode", false, "Two-digit Indian GST state code. Keep leading zeroes.", "27");
    private static readonly Field Billing = new("billingAddress", false, "Full address for billing.", "12 Market Road");

    private static readonly Field[] Customers =
    [
        LegalName with { Example = "Example Materials Buyer" },
        TradeName, Gstin, Pan,
        new("customerCategory", false, "Use a category already used by your company."),
        City, State, Billing,
        new("customerGroup", false, "Use your company's existing customer group name."),
        new("creditLimit", false, "Non-negative decimal amount.", "25000.00"),
        new("creditDays", false, "Whole number from 0 to 3650.", "30"),
        new("creditPolicy", false, "Use the credit policy value shown on the customer form."),
        new("creditStatus", false, "Use the credit status shown on the customer form.")
    ];

    private static readonly Field[] Suppliers =
    [
        LegalName with { Example = "Example Materials Supplier" },
        TradeName, Gstin, Pan, City, State, Billing,
        new("isMsme", false, "True or false.", "false"),
        new("udyamNumber", false, "If registered, use UDYAM-XX-00-0000000 format."),
        new("tdsCategory", false, "Use the supplier withholding category configured by your company.")
    ];

    private static readonly Field[] Sites =
    [
        new("customer", true, "Use the GSTIN or exact legal or trading name of an active customer. Create the customer first.", "Example Materials Buyer"),
        new("branch", false, "Use the exact branch name from Company Setup, if applicable.", "Pune"),
        new("name", true, "Name of the delivery site.", "Example Site"),
        new("address", true, "Delivery address.", "14 Industrial Road"),
        City with { Required = true },
        State with { Required = true },
        Gstin,
        new("latitude", false, "Decimal degrees from -90 to 90."),
        new("longitude", false, "Decimal degrees from -180 to 180."),
        new("accessNotes", false, "Delivery instructions for this site.", "Use Gate 2")
    ];

    private static readonly Field[] Products =
    [
        new("code", true, "Business code for this product.", "SAMPLE-001"),
        new("name", true, "Name of the product.", "Sample ready-mix concrete"),
        new("category", true, "Select a category available on the product form.", "RMC"),
        new("hsnCode", true, "Confirm the HSN classification for the product. Keep leading zeroes.", "3824"),
        new("baseUnitCode", true, "Code of an active base unit in your Units master.", "M3"),
        new("categoryAttributesJson", false, "JSON object with the category fields. RMC requires a grade.",
            """{"grade":"M30","defaultSlump":100,"aggregateSize":20}"""),
        new("qualityReference", false, "Quality standard or other product quality reference."),
        new("traceable", false, "True or false.", "false")
    ];

    private static readonly Field[] PaymentTerms =
    [
        new("name", true, "Payment term name, up to 100 characters. Existing terms are skipped.", "Net 30"),
        new("dueDays", true, "Whole number of days from 0 to 3650. Enter 0 for immediate payment.", "30"),
    ];

    private static readonly Field[] Units =
    [
        new("unitCode", true, "Business code used to look up the unit when importing products or conversions.", "BAG"),
        new("name", true, "Unit name, up to 80 characters.", "Bag"),
        new("symbol", true, "Short label, up to 16 characters.", "bag"),
    ];

    private static readonly Field[] UnitConversions =
    [
        new("fromUnitCode", true, "Code of an active unit. Create both units before importing conversions.", "BOX"),
        new("toUnitCode", true, "Code of a different active unit.", "EA"),
        new("factor", true, "Number of destination units in one source unit. Enter only one row per pair.", "10"),
    ];

    private static readonly Field[] Contacts =
    [
        new("party", true, "GSTIN or unique exact legal or trading name of an active party.", "Example Materials Buyer"),
        new("site", false, "Exact name of an active site belonging to the selected customer.", "Example Site"),
        new("name", true, "Contact name, up to 150 characters.", "Example Contact"),
        new("role", true, "Contact role, up to 80 characters.", "Site coordinator"),
        new("email", false, "Provide an email address or mobile number. Import does not grant communication consent.", "contact@example.invalid"),
        new("mobile", false, "Paste as text in international format with the plus sign and country code."),
    ];

    private static readonly Field[] Plants =
    [
        new("supplier", true, "GSTIN or unique exact legal or trading name of an active supplier.", "Example Materials Supplier"),
        new("branch", false, "Exact branch name in Company Setup."),
        new("name", true, "Plant name, unique within the supplier.", "Example Plant"),
        new("address", true, "Plant street address.", "14 Industrial Road"),
        City with { Required = true },
        State with { Required = true },
        new("capacityPerHour", false, "Non-negative capacity per hour with up to three decimal places.", "25.5"),
        new("grades", false, "Grade names separated by semicolons.", "M25; M30"),
    ];

    private static readonly Field[] Transporters =
    [
        LegalName with { Example = "Example Transport" },
        TradeName, Gstin, Pan,
        City with { Guidance = "Town or city. Provide the city, GSTIN or PAN for duplicate checking." },
        State, Billing,
    ];

    private static readonly Field[] Vehicles =
    [
        new("registrationNumber", true, "Vehicle registration number as shown on the vehicle documents.", "MH12AB1234"),
        new("type", true, "Vehicle type, up to 32 characters.", "Transit mixer"),
        new("capacity", true, "Positive capacity with up to three decimal places.", "6"),
        new("capacityUnitCode", true, "Code of an active capacity unit in the Units master.", "M3"),
        new("ownership", true, "Enter Own or Hired.", "Hired"),
        new("transporter", false, "Required for hired vehicles. Use the GSTIN or unique name of an active transporter.", "Example Transport"),
        new("insuranceExpiresOn", false, "Enter as text in YYYY-MM-DD format.", "2027-12-31"),
        new("pucExpiresOn", false, "Enter as text in YYYY-MM-DD format.", "2027-12-31"),
        new("fitnessExpiresOn", false, "Enter as text in YYYY-MM-DD format.", "2027-12-31"),
    ];

    private static readonly Field[] Drivers =
    [
        new("name", true, "Driver name, up to 150 characters.", "Example Driver"),
        new("mobile", true, "Enter as text in international format, including the plus sign and country code."),
        new("licenceNumber", true, "Licence number, up to 40 characters.", "EXAMPLE-001"),
        new("licenceExpiresOn", true, "Enter as text in YYYY-MM-DD format.", "2027-12-31"),
        new("vehicleRegistration", false, "Registration of an active vehicle in the Vehicles master.", "MH12AB1234"),
    ];

    private static readonly Field[] Equipment =
    [
        new("name", true, "Equipment name, up to 160 characters. Use a unique name within the equipment type.", "Site Pump 1"),
        new("equipmentType", true, "Equipment type, up to 48 characters.", "Pump"),
        new("pumpType", true, "Pump type, up to 32 characters.", "Line"),
        new("capacity", false, "Non-negative decimal capacity with up to three decimal places.", "12.5"),
        new("capacityUnitCode", false, "Code of an active capacity unit in the Units master.", "M3"),
        new("owner", false, "GSTIN or exact legal or trading name of an active party.", "Example Materials Supplier"),
        new("insuranceExpiresOn", false, "Enter as text in YYYY-MM-DD format.", "2027-12-31"),
        new("fitnessExpiresOn", false, "Enter as text in YYYY-MM-DD format.", "2027-12-31"),
    ];

    private static readonly Field[] ChargeTypes =
    [
        new("code", true, "Charge code used in company configuration. Existing codes are skipped.", "FREIGHT"),
        new("name", true, "Display name, up to 100 characters.", "Freight"),
        new("hsnCode", false, "Company-approved HSN or SAC code, up to 16 characters. Keep leading zeroes."),
        new("defaultSurchargeRate", false, "Company-approved non-negative surcharge rate, with up to four decimal places."),
        new("defaultTaxRatePercent", false, "Company-approved percentage from 0 to 100, with up to four decimal places."),
    ];
}
