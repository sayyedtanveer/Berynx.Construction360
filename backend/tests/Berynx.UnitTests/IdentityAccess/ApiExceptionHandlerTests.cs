using Berynx.Api.Errors;
using Berynx.Api.Onboarding;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NUnit.Framework;

namespace Berynx.UnitTests.IdentityAccess;

[TestFixture]
public sealed class ApiExceptionHandlerTests
{
    [Test]
    public void MonthlyApiQuotaUsesTooManyRequestsStatus()
    {
        Assert.That(
            ApiExceptionHandler.StatusCodeFor(new TenantApiQuotaExceededException(), false, true),
            Is.EqualTo(429));
    }

    [Test]
    public void MalformedRequestUsesBadRequestStatusEvenWhenRoutingFails() =>
        Assert.That(ApiExceptionHandler.StatusCodeFor(new BadHttpRequestException("Invalid query parameter."), false, true),
            Is.EqualTo(400));

    [TestCase(PostgresErrorCodes.SerializationFailure)]
    [TestCase(PostgresErrorCodes.DeadlockDetected)]
    public void ConcurrentTransactionAbortUsesConflictStatusWithOrWithoutEfWrapper(string state)
    {
        var databaseError = new PostgresException("Fixture write conflict.", "ERROR", "ERROR", state);
        Assert.That(ApiExceptionHandler.StatusCodeFor(databaseError, false, true), Is.EqualTo(409));
        Assert.That(ApiExceptionHandler.StatusCodeFor(new DbUpdateException("Fixture update failed.", databaseError), false, true),
            Is.EqualTo(409));
    }

    [TestCase(false, false, 401)]
    [TestCase(false, true, 403)]
    [TestCase(true, false, 401)]
    [TestCase(true, true, 401)]
    public void UnauthorizedStatusDistinguishesAuthenticationFromAuthorization(
        bool isAuthenticationEndpoint,
        bool isAuthenticated,
        int expectedStatus)
    {
        var status = ApiExceptionHandler.StatusCodeFor(
            new UnauthorizedAccessException(),
            isAuthenticationEndpoint,
            isAuthenticated);

        Assert.That(status, Is.EqualTo(expectedStatus));
    }
}
