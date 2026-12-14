using BusTicket.Application.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace BusTicket.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the real API in memory (real HTTP pipeline, real SQLite file) with its own temp database.
/// Test-only controllers from this assembly are added so error handling and policies can be exercised
/// end to end. The clock is replaceable so time-based rules can be tested.
/// </summary>
public class BusTicketApiFactory : WebApplicationFactory<Program>
{
    public const string AllowedWebOrigin = "https://web.test";

    // Test-only values; real secrets come from user-secrets / environment variables.
    public const string TestSigningKey = "integration-tests-only-signing-key-0123456789abcdef";
    public const string PlatformAdminEmail = "platform.admin@busticket.test";
    public const string PlatformAdminPassword = "platform-admin-test-password";

    private readonly TempSqliteDatabase _database;
    private readonly bool _ownsDatabase;

    public BusTicketApiFactory() : this(new TempSqliteDatabase()) => _ownsDatabase = true;

    internal BusTicketApiFactory(TempSqliteDatabase database) => _database = database;

    public string DatabaseFilePath => _database.FilePath;

    public TestClock Clock => Services.GetRequiredService<TestClock>();

    public TestPaymentGateway Payments => Services.GetRequiredService<TestPaymentGateway>();

    public TestPnrGenerator Pnrs => Services.GetRequiredService<TestPnrGenerator>();

    /// <summary>Requests per window per IP on the auth endpoints; high by default so tests do not trip it.</summary>
    protected virtual int AuthPermitLimit => 10_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _database.ConnectionString);
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedWebOrigin);
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("Seed:PlatformAdmin:Email", PlatformAdminEmail);
        builder.UseSetting("Seed:PlatformAdmin:Password", PlatformAdminPassword);
        builder.UseSetting("RateLimiting:Auth:PermitLimit", AuthPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));

        // Tests run the sweeper explicitly (IBookingSweeper.SweepOnceAsync) so its timing is deterministic.
        builder.UseSetting("BookingSweeper:Enabled", "false");

        builder.ConfigureServices(services =>
            services.AddControllers().AddApplicationPart(typeof(BusTicketApiFactory).Assembly));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TestClock>();
            services.AddSingleton<IClock>(serviceProvider => serviceProvider.GetRequiredService<TestClock>());
            services.AddSingleton<TestPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(serviceProvider => serviceProvider.GetRequiredService<TestPaymentGateway>());
            services.AddSingleton<TestPnrGenerator>();
            services.AddSingleton<IPnrGenerator>(serviceProvider => serviceProvider.GetRequiredService<TestPnrGenerator>());
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_ownsDatabase)
            _database.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>Factory with a tiny auth rate limit, used to prove the limiter works.</summary>
public sealed class RateLimitedApiFactory : BusTicketApiFactory
{
    public const int Limit = 3;

    protected override int AuthPermitLimit => Limit;
}
