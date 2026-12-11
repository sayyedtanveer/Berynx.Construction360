namespace Berynx.Api.IdentityAccess;

public static class AuthEndpoints
{
    public sealed record LoginRequest(string Email, string Password);
    public sealed record TenantSelectionRequest(string ChallengeToken, Guid TenantId);
    public sealed record MfaLoginRequest(string ChallengeToken, string Code);
    public sealed record MfaSetupChallengeRequest(string ChallengeToken);
    public sealed record MfaSetupConfirmRequest(string ChallengeToken, string Code);
    public sealed record ForgotPasswordRequest(string Email);
    public sealed record ResetPasswordRequest(string Email, string Token, string Password);
    public sealed record InvitationActivationRequest(string Token, string? Password);

    public static void MapAuthEndpoints(this RouteGroupBuilder auth)
    {
        auth.MapPost("/login", async (LoginRequest request, M02AuthenticationService authentication,
            HttpContext context, CancellationToken ct) =>
                AuthResponse(context, await authentication.Login(request.Email, request.Password, ct)))
            .AllowAnonymous();

        auth.MapPost("/tenant-selection", async (TenantSelectionRequest request,
            M02AuthenticationService authentication, HttpContext context, CancellationToken ct) =>
                AuthResponse(context, await authentication.SelectTenant(
                    request.ChallengeToken, request.TenantId, ct)))
            .AllowAnonymous();

        auth.MapPost("/mfa", async (MfaLoginRequest request, M02AuthenticationService authentication,
            HttpContext context, CancellationToken ct) =>
                AuthResponse(context, await authentication.CompleteMfa(
                    request.ChallengeToken, request.Code, ct)))
            .AllowAnonymous();

        auth.MapPost("/mfa/setup/begin", async (MfaSetupChallengeRequest request,
            M02AuthenticationService authentication, CancellationToken ct) =>
            {
                var setup = await authentication.BeginRequiredMfaSetup(request.ChallengeToken, ct);
                return Results.Ok(new { setup.ProvisioningUri, setup.ManualKey });
            }).AllowAnonymous();

        auth.MapPost("/mfa/setup/confirm", async (MfaSetupConfirmRequest request,
            M02AuthenticationService authentication, HttpContext context, CancellationToken ct) =>
                AuthResponse(context, await authentication.CompleteRequiredMfaSetup(
                    request.ChallengeToken, request.Code, ct)))
            .AllowAnonymous();

        auth.MapPost("/refresh", async (HttpContext context, M02AuthenticationService authentication,
            CancellationToken ct) =>
            {
                var refresh = context.Request.Cookies["m02_refresh"];
                if (string.IsNullOrWhiteSpace(refresh))
                    throw new UnauthorizedAccessException();
                try
                {
                    return AuthResponse(context, await authentication.Refresh(refresh, ct));
                }
                catch (UnauthorizedAccessException)
                {
                    ClearRefreshCookie(context);
                    throw;
                }
            }).AllowAnonymous();

        auth.MapPost("/password/forgot", async (ForgotPasswordRequest request,
            M02AuthenticationService authentication, M02AccountEmailSender emailSender,
            ILoggerFactory loggerFactory,
            IWebHostEnvironment environment, IConfiguration configuration,
            HttpContext context, CancellationToken ct) =>
            {
                string? developmentResetUrl = null;
                var localDevelopmentResetEnabled =
                    environment.IsDevelopment() &&
                    configuration["BERYNX_ENABLE_LOCAL_PASSWORD_RESET"] == "1" &&
                    context.Connection.RemoteIpAddress is { } remoteAddress &&
                    System.Net.IPAddress.IsLoopback(remoteAddress);
                var deliveryStatus = "unconfirmed";
                var message =
                    "If the account is eligible, reset instructions are requested through the configured email channel. Delivery is not confirmed here; contact your administrator if they do not arrive.";
                if (localDevelopmentResetEnabled)
                {
                    deliveryStatus = "local-pending";
                    message = "No email is sent by the local reset flow. If the account is eligible, a one-time local reset link will be shown.";
                }
                else if (!emailSender.IsPasswordResetConfigured)
                {
                    deliveryStatus = "unavailable";
                    message = "Password reset email delivery is not configured. Contact your administrator.";
                }
                try
                {
                    developmentResetUrl = await authentication.ForgotPassword(
                        request.Email, localDevelopmentResetEnabled, ct);
                    if (developmentResetUrl is not null)
                    {
                        deliveryStatus = "local-link";
                        message = "A local development reset link is ready. No email was sent.";
                        context.Response.Headers.CacheControl = "no-store";
                    }
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    loggerFactory.CreateLogger("M02PasswordReset").LogWarning(
                        "Password reset request could not be delivered ({ExceptionType}).",
                        error.GetType().Name);
                    if (!localDevelopmentResetEnabled)
                    {
                        deliveryStatus = "unconfirmed";
                        message =
                            "If the account is eligible, a reset request was processed, but delivery could not be confirmed. Contact your administrator if instructions do not arrive.";
                    }
                    else
                    {
                        deliveryStatus = "unavailable";
                        message = "The local development reset flow is unavailable. No email was sent.";
                    }
                }
                return Results.Ok(new
                {
                    message,
                    deliveryStatus,
                    developmentResetUrl
                });
            }).AllowAnonymous();

        auth.MapPost("/password/reset", async (ResetPasswordRequest request,
            M02AuthenticationService authentication, CancellationToken ct) =>
            {
                await authentication.ResetPassword(request.Email, request.Token, request.Password, ct);
                return Results.NoContent();
            }).AllowAnonymous();

        auth.MapPost("/invitation/activate", async (InvitationActivationRequest request,
            M02AuthenticationService authentication, CancellationToken ct) =>
            {
                await authentication.ActivateInvitation(request.Token, request.Password, ct);
                return Results.NoContent();
            }).AllowAnonymous();

        auth.MapGet("/refresh-state", (HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return Results.Ok(new
                {
                    hasRefreshSession = !string.IsNullOrWhiteSpace(context.Request.Cookies["m02_refresh"])
                });
            }).AllowAnonymous();
    }

    internal static IResult AuthResponse(HttpContext context, M02AuthResult result)
    {
        if (!string.IsNullOrWhiteSpace(result.RefreshToken))
        {
            context.Response.Cookies.Append("m02_refresh", result.RefreshToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api/v1/m02/auth",
                MaxAge = TimeSpan.FromDays(14)
            });
        }
        return Results.Ok(result with { RefreshToken = null });
    }

    internal static void ClearRefreshCookie(HttpContext context) =>
        context.Response.Cookies.Delete("m02_refresh", new CookieOptions
        {
            Path = "/api/v1/m02/auth",
            Secure = true,
            HttpOnly = true,
            SameSite = SameSiteMode.Strict
        });
}
