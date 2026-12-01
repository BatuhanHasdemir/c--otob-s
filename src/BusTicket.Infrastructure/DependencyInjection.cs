using BusTicket.Application.Abstractions;
using BusTicket.Infrastructure.Persistence;
using BusTicket.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BusTicket.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Default";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Options are built lazily from the final configuration, so test hosts can override the connection string.
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
            var connectionString = SqliteConnectionStrings.Resolve(
                configuration.GetConnectionString(ConnectionStringName),
                environment.ContentRootPath);

            options.UseSqlite(connectionString);
            options.AddInterceptors(SqlitePragmaInterceptor.Instance);
        });

        services.AddScoped<IApplicationDbContext>(serviceProvider => serviceProvider.GetRequiredService<AppDbContext>());
        services.AddScoped<DatabaseInitializer>();
        services.AddSingleton<IClock, SystemClock>();

        return services;
    }

    /// <summary>Creates the data directory, enables WAL and applies migrations.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
        await initializer.InitializeAsync(cancellationToken);
    }
}
