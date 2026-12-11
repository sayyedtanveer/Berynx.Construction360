using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Masters;

public sealed partial class EfMastersWriteStore
{
    private const string ProductEditImport = "product-edits";
    private sealed record ProductEditReference(Guid ProductId, long Version, string Code);

    public async Task<string[][]> ExportProductEdits(M02User user, string? search, CancellationToken ct)
    {
        var products = db.Set<M03Product>().AsNoTracking().Where(product => product.IsActive);
        var term = search?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(term))
            products = products.Where(product => product.Name.ToLower().Contains(term) ||
                product.Code.ToLower().Contains(term));
        var records = await products.OrderBy(product => product.Code).Take(5001)
            .Select(product => new { product.ProductId, product.Version, product.Code, product.Name, product.QualityReference })
            .ToArrayAsync(ct);
        if (records.Length > 5000)
            throw new ValidationException("Filter products by code or name to export up to 5,000 records.");

        var protector = ProductEditProtector(user);
        var rows = records.Select(product => new[] { product.Code, product.Name, product.QualityReference,
            protector.Protect(JsonSerializer.Serialize(new ProductEditReference(product.ProductId, product.Version, product.Code))) })
            .ToArray();
        masters.Audit(user, "Export", "M03Product", Guid.Empty, null, new { format = "ProductEditWorkbook", count = rows.Length });
        await db.SaveChangesAsync(ct);
        return rows;
    }

    private IDataProtector ProductEditProtector(M02User user) =>
        dataProtection.CreateProtector("M03.ProductEditWorkbook.v1", user.TenantId.ToString("D"));

    private async Task RequireMasterEdit(M02User user, CancellationToken ct)
    {
        await masters.RequireTenantWide(user, "masters.view", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
    }

    private async Task<M03Product> ResolveProductEdit(M02User user, Dictionary<string, string> values,
        CancellationToken ct)
    {
        var code = ImportValue(values, "code");
        var token = ImportValue(values, "rowreference");
        if (token.Length is 0 or > 1000)
            throw new ValidationException("Keep the exported product code and row reference.");
        ValidateProductEditText(values);

        ProductEditReference? reference;
        try
        {
            reference = JsonSerializer.Deserialize<ProductEditReference>(ProductEditProtector(user).Unprotect(token));
        }
        catch (Exception error) when (error is CryptographicException or JsonException)
        {
            throw new ValidationException("The row reference is invalid for this company. Export the products again.");
        }
        if (reference is null || !string.Equals(reference.Code, code, StringComparison.Ordinal))
            throw new ValidationException("The product code differs from the exported code. Export the products again.");
        var product = await db.Set<M03Product>().SingleOrDefaultAsync(row =>
            row.IsActive && row.ProductId == reference.ProductId, ct);
        if (product is null || product.Version != reference.Version || product.Code != reference.Code)
            throw new ValidationException("The product changed after export. Export the products again before editing.");
        return product;
    }

    internal static void ValidateProductEditText(Dictionary<string, string> values)
    {
        var name = ImportValue(values, "name");
        var qualityReference = ImportValue(values, "qualityreference");
        if (name.Length is 0 or > 180)
            throw new ValidationException("Enter a product name of up to 180 characters.");
        if (!values.ContainsKey("qualityreference") || qualityReference.Length > 500)
            throw new ValidationException("Keep the quality reference column and use at most 500 characters.");

        try
        {
            XmlConvert.VerifyXmlChars(name);
            XmlConvert.VerifyXmlChars(qualityReference);
        }
        catch (XmlException)
        {
            throw new ValidationException("The product name or quality reference contains a character that Excel cannot store.");
        }
    }

    private async Task ApplyProductEdit(M02User user, Dictionary<string, string> values,
        List<ImportUndoItem> undo, CancellationToken ct)
    {
        var product = await ResolveProductEdit(user, values, ct);
        var name = ImportValue(values, "name");
        var qualityReference = ImportValue(values, "qualityreference");
        if (product.Name == name && product.QualityReference == qualityReference)
            return;

        var before = new { product.Name, product.QualityReference };
        var undoSnapshot = JsonSerializer.Serialize(product);
        product.Name = name;
        product.QualityReference = qualityReference;
        product.Version++;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        undo.Add(new ImportUndoItem("product", product.ProductId, false, product.Version, undoSnapshot));
        masters.Audit(user, "ImportUpdate", "M03Product", product.ProductId, before,
            new { product.Name, product.QualityReference });
    }
}
