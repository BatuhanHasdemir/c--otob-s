using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace BusTicket.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the API the way <c>dotnet run</c> does on a developer machine: Development environment with the
/// demo seed switched on, so the demo data is loaded at startup into this factory's own temp database.
/// </summary>
public sealed class DemoSeedApiFactory : BusTicketApiFactory
{
    // Test-only value; the real one comes from user-secrets.
    public const string DemoPassword = "demo-seed-test-password";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseEnvironment(Environments.Development);
        builder.UseSetting("Seed:Demo:Enabled", "true");
        builder.UseSetting("Seed:Demo:Password", DemoPassword);
    }
}

/// <summary>An environment name for constructing the seeder directly.</summary>
public sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = environmentName;

    public string ApplicationName { get; set; } = "BusTicket.Api";

    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
