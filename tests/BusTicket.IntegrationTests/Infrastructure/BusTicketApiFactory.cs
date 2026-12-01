using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace BusTicket.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the real API in memory (real HTTP pipeline, real SQLite file) with its own temp database.
/// Test-only controllers from this assembly are added so error handling can be exercised end to end.
/// </summary>
public sealed class BusTicketApiFactory : WebApplicationFactory<Program>
{
    public const string AllowedWebOrigin = "https://web.test";

    private readonly TempSqliteDatabase _database = new();

    public string DatabaseFilePath => _database.FilePath;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _database.ConnectionString);
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedWebOrigin);

        builder.ConfigureServices(services =>
            services.AddControllers().AddApplicationPart(typeof(BusTicketApiFactory).Assembly));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _database.Dispose();
    }
}
