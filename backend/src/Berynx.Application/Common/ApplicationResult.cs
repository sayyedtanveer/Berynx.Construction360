namespace Berynx.Application.Common;

public enum ApplicationResultKind
{
    Ok,
    Created,
    Accepted,
    NotFound,
    Forbid,
    Conflict,
    ServiceUnavailable,
    ValidationProblem,
    Gone
}

public sealed record ApplicationResult(
    ApplicationResultKind Kind,
    object? Payload = null,
    string? Location = null,
    string? Title = null,
    string? Detail = null,
    IDictionary<string, string[]>? ValidationErrors = null)
{
    public static ApplicationResult Ok(object? payload = null) =>
        new(ApplicationResultKind.Ok, payload);

    public static ApplicationResult Created(string location, object? payload = null) =>
        new(ApplicationResultKind.Created, payload, location);

    public static ApplicationResult Accepted(string location, object? payload = null) =>
        new(ApplicationResultKind.Accepted, payload, location);

    public static ApplicationResult NotFound(object? payload = null) =>
        new(ApplicationResultKind.NotFound, payload);

    public static ApplicationResult Forbid() =>
        new(ApplicationResultKind.Forbid);

    public static ApplicationResult Conflict(object? payload = null) =>
        new(ApplicationResultKind.Conflict, payload);

    public static ApplicationResult ServiceUnavailable(string title, string detail) =>
        new(ApplicationResultKind.ServiceUnavailable, Title: title, Detail: detail);

    public static ApplicationResult ValidationProblem(IDictionary<string, string[]> errors) =>
        new(ApplicationResultKind.ValidationProblem, ValidationErrors: errors);

    public static ApplicationResult Gone() =>
        new(ApplicationResultKind.Gone);
}
