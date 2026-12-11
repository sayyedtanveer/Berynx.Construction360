namespace Berynx.Application.Gst;

public interface IGstReadStore
{
    Task<object> GetWorkspace(Guid userId, DateOnly periodStart, CancellationToken ct);
    Task<object> ExportGstr1(Guid userId, DateOnly periodStart, CancellationToken ct);
    Task<GstPurchaseTaxRow[]> ExportPurchaseTax(Guid userId, DateOnly periodStart, int maxRows, CancellationToken ct);
    Task<GstDocumentRegisterPage> GetDocumentRegister(
        Guid userId, GstDocumentRegisterFilter filter, int page, CancellationToken ct);
    Task<GstDocumentRegisterExport> ExportDocumentRegister(
        Guid userId, GstDocumentRegisterFilter filter, int maxRows, CancellationToken ct);
}
