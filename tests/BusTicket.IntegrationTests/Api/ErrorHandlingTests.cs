using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BusTicket.IntegrationTests.Infrastructure;

namespace BusTicket.IntegrationTests.Api;

/// <summary>Every error is ProblemDetails with a stable <c>code</c>; expected failures never become 500.</summary>
public sealed class ErrorHandlingTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Theory]
    [InlineData("/test/errors/app-conflict", HttpStatusCode.Conflict, "bus_schedule_conflict")]
    [InlineData("/test/errors/app-not-found", HttpStatusCode.NotFound, "not_found")]
    [InlineData("/test/errors/domain", HttpStatusCode.UnprocessableEntity, "gender_rule_violation")]
    [InlineData("/test/errors/concurrency", HttpStatusCode.Conflict, "concurrency_conflict")]
    [InlineData("/test/errors/database-busy", HttpStatusCode.Conflict, "concurrency_conflict")]
    [InlineData("/test/errors/unique-violation", HttpStatusCode.Conflict, "concurrency_conflict")]
    [InlineData("/test/errors/unhandled", HttpStatusCode.InternalServerError, "internal_error")]
    [InlineData("/api/does-not-exist", HttpStatusCode.NotFound, "not_found")]
    public async Task Errors_are_problem_details_with_code(string url, HttpStatusCode expectedStatus, string expectedCode)
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await ReadJsonAsync(response);
        Assert.Equal((int)expectedStatus, problem.GetProperty("status").GetInt32());
        Assert.Equal(expectedCode, problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Application_error_extensions_are_returned()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/test/errors/app-conflict", TestContext.Current.CancellationToken);

        var problem = await ReadJsonAsync(response);
        var dates = problem.GetProperty("conflictingDates").EnumerateArray().Select(d => d.GetString()).ToArray();
        Assert.Equal(["2026-12-24", "2026-12-25"], dates);
    }

    [Fact]
    public async Task Unhandled_exception_does_not_leak_internal_details()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/test/errors/unhandled", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("secret internal detail", body);
        Assert.DoesNotContain("InvalidOperationException", body);
    }

    [Fact]
    public async Task Model_validation_failure_returns_400_validation_failed()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/test/errors/validate",
            new { fullName = "A" },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadJsonAsync(response);
        Assert.Equal("validation_failed", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty("FullName", out _));
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return JsonDocument.Parse(json).RootElement;
    }
}
