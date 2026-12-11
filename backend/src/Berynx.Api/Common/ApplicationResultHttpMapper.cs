using Berynx.Application.Common;

namespace Berynx.Api.Common;

public static class ApplicationResultHttpMapper
{
    public static IResult ToHttpResult(this ApplicationResult result) => result.Kind switch
    {
        ApplicationResultKind.Ok => result.Payload is null ? Results.Ok() : Results.Ok(result.Payload),
        ApplicationResultKind.Created => Results.Created(result.Location ?? string.Empty, result.Payload),
        ApplicationResultKind.Accepted => Results.Accepted(result.Location ?? string.Empty, result.Payload),
        ApplicationResultKind.NotFound => result.Payload is null ? Results.NotFound() : Results.NotFound(result.Payload),
        ApplicationResultKind.Forbid => Results.Forbid(),
        ApplicationResultKind.Conflict => Results.Conflict(result.Payload),
        ApplicationResultKind.ServiceUnavailable => Results.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: result.Title,
            detail: result.Detail),
        ApplicationResultKind.ValidationProblem => Results.ValidationProblem(result.ValidationErrors!),
        ApplicationResultKind.Gone => Results.StatusCode(StatusCodes.Status410Gone),
        _ => Results.StatusCode(500)
    };
}
