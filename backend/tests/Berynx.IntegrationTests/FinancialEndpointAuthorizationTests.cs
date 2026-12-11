using System.Net;
using System.Net.Http.Json;
using NUnit.Framework;

namespace Berynx.IntegrationTests;

[NonParallelizable]
public sealed class FinancialEndpointAuthorizationTests
{
    private TestEnvironment environment = null!;
    private TestApplicationFactory factory = null!;
    private HttpClient client = null!;

    [OneTimeSetUp]
    public void SetUp()
    {
        environment = new TestEnvironment(new Dictionary<string, string?>
        {
            ["ConnectionStrings__DefaultConnection"] =
                "Host=127.0.0.1;Port=1;Database=unused;Username=test",
        });
        factory = new TestApplicationFactory();
        client = factory.CreateClient();
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        client.Dispose();
        factory.Dispose();
        environment.Dispose();
    }

    [TestCase("GET", "/api/v1/m10/invoices")]
    [TestCase("GET", "/api/v1/m06/order-overview/availability")]
    [TestCase("GET", "/api/v1/m06/orders/00000000-0000-0000-0000-000000000001/overview")]
    [TestCase("GET", "/api/v1/m07/purchase-orders/00000000-0000-0000-0000-000000000001/supplier-invoice-matches")]
    [TestCase("GET", "/api/v1/m07/payables")]
    [TestCase("GET", "/api/v1/m07/supplier-offers?branchId=00000000-0000-0000-0000-000000000001")]
    [TestCase("GET", "/api/v1/m07/supplier-offers/import/history?branchId=00000000-0000-0000-0000-000000000001")]
    [TestCase("POST", "/api/v1/m07/supplier-offers")]
    [TestCase("PUT", "/api/v1/m07/supplier-offers/00000000-0000-0000-0000-000000000001")]
    [TestCase("GET", "/api/v1/m07/supplier-statements/options")]
    [TestCase("GET", "/api/v1/m07/supplier-statements?branchId=00000000-0000-0000-0000-000000000001&supplierId=00000000-0000-0000-0000-000000000002&from=2026-12-01&to=2026-12-02")]
    [TestCase("GET", "/api/v1/m07/supplier-statements/export.csv?branchId=00000000-0000-0000-0000-000000000001&supplierId=00000000-0000-0000-0000-000000000002&from=2026-12-01&to=2026-12-02")]
    [TestCase("GET", "/api/v1/m07/supplier-payments")]
    [TestCase("GET", "/api/v1/m07/supplier-payments/options")]
    [TestCase("POST", "/api/v1/m07/supplier-payments")]
    [TestCase("POST", "/api/v1/m07/supplier-payments/preview")]
    [TestCase("POST", "/api/v1/m07/supplier-payments/00000000-0000-0000-0000-000000000001/apply-advance")]
    [TestCase("POST", "/api/v1/m07/supplier-payments/00000000-0000-0000-0000-000000000001/reverse")]
    [TestCase("GET", "/api/v1/m07/settings/supplier-withholding")]
    [TestCase("POST", "/api/v1/m07/settings/supplier-withholding")]
    [TestCase("POST", "/api/v1/m07/purchase-orders/00000000-0000-0000-0000-000000000001/supplier-invoices")]
    [TestCase("POST", "/api/v1/m07/purchase-orders/00000000-0000-0000-0000-000000000001/supplier-invoices/00000000-0000-0000-0000-000000000002/post")]
    [TestCase("POST", "/api/v1/m07/purchase-orders/00000000-0000-0000-0000-000000000001/supplier-invoices/00000000-0000-0000-0000-000000000002/reverse")]
    [TestCase("GET", "/api/v1/m15/briefing")]
    [TestCase("POST", "/api/v1/m05/quotations/00000000-0000-0000-0000-000000000001/whatsapp-share")]
    [TestCase("GET", "/api/v1/m10/settings")]
    [TestCase("GET", "/api/v1/m11/receipt-options")]
    [TestCase("GET", "/api/v1/m11/notes")]
    [TestCase("GET", "/api/v1/m11/notes/00000000-0000-0000-0000-000000000001")]
    [TestCase("GET", "/api/v1/m11/receipts/00000000-0000-0000-0000-000000000001")]
    [TestCase("GET", "/api/v1/m02/approvals/00000000-0000-0000-0000-000000000001/request")]
    [TestCase("GET", "/api/v1/m13/purchase-tax/export.csv?periodStart=2026-12-01")]
    [TestCase("GET", "/api/v1/m13/document-register?periodStart=2026-12-01")]
    [TestCase("GET", "/api/v1/m13/document-register/export.csv?periodStart=2026-12-01")]
    [TestCase("GET", "/api/v1/m11/customers/00000000-0000-0000-0000-000000000001/statement")]
    [TestCase("GET", "/api/v1/m11/customer-statement-options")]
    [TestCase("GET", "/api/v1/m16/reports/R-A01")]
    [TestCase("GET", "/api/v1/m16/reports/R-A01/export.csv")]
    [TestCase("GET", "/api/v1/m12/trial-balance")]
    [TestCase("GET", "/api/v1/m12/ledger")]
    [TestCase("GET", "/api/v1/m12/statements")]
    [TestCase("GET", "/api/v1/m08/dispatch-board")]
    [TestCase("GET", "/api/v1/m09/challans")]
    [TestCase("POST", "/api/v1/m08/trips/00000000-0000-0000-0000-000000000001/evidence-review")]
    [TestCase("POST", "/api/v1/m10/invoices/drafts")]
    [TestCase("POST", "/api/v1/m10/invoices/00000000-0000-0000-0000-000000000001/einvoice")]
    [TestCase("POST", "/api/v1/m10/invoices/00000000-0000-0000-0000-000000000001/einvoice/cancel")]
    [TestCase("POST", "/api/v1/m10/invoices/00000000-0000-0000-0000-000000000001/cancel")]
    [TestCase("POST", "/api/v1/m11/receipts/drafts")]
    [TestCase("POST", "/api/v1/m11/receipts/00000000-0000-0000-0000-000000000001/cancel")]
    [TestCase("POST", "/api/v1/m11/receipts/00000000-0000-0000-0000-000000000001/cheque-action")]
    [TestCase("POST", "/api/v1/m11/receipts/00000000-0000-0000-0000-000000000001/refund-advance")]
    [TestCase("POST", "/api/v1/m11/notes/drafts")]
    [TestCase("POST", "/api/v1/m12/vouchers/manual")]
    [TestCase("POST", "/api/v1/m12/vouchers/00000000-0000-0000-0000-000000000001/reverse")]
    [TestCase("POST", "/api/v1/m12/periods/unlock")]
    public async Task Financial_routes_reject_anonymous_requests_before_database_access(
        string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT")
            request.Content = JsonContent.Create(new { });

        using var response = await client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
