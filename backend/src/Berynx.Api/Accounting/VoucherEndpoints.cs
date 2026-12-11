using Berynx.Api.Common;
using Berynx.Application.Accounting;
using Berynx.Application.Accounting.Commands.Vouchers;
using Berynx.Application.Accounting.Queries;

namespace Berynx.Api.Accounting;

public static class VoucherEndpoints
{
    public static void MapVoucherEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/vouchers/manual", async (
            M12PostVoucherRequest request,
            PostManualVoucherHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new PostManualVoucherCommand(request), ct)).ToHttpResult());

        api.MapGet("/vouchers", async (
            Guid? branchId,
            DateOnly? from,
            DateOnly? to,
            int? page,
            int? pageSize,
            ListVouchersHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new ListVouchersQuery(branchId, from, to, page, pageSize), ct)).ToHttpResult());

        api.MapGet("/vouchers/{voucherId:guid}", async (
            Guid voucherId,
            GetVoucherByIdHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new GetVoucherByIdQuery(voucherId), ct)).ToHttpResult());

        api.MapPost("/vouchers/{voucherId:guid}/reverse", async (
            Guid voucherId,
            M12ReverseVoucherRequest request,
            ReverseManualVoucherHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new ReverseManualVoucherCommand(voucherId, request), ct)).ToHttpResult());
    }
}
