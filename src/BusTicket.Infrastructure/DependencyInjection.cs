using BusTicket.Application.Abstractions;
using BusTicket.Application.Audit;
using BusTicket.Application.Auth;
using BusTicket.Application.Bookings;
using BusTicket.Application.Tickets;
using BusTicket.Infrastructure.Audit;
using BusTicket.Infrastructure.BackgroundJobs;
using BusTicket.Infrastructure.Identity;
using BusTicket.Infrastructure.Payments;
using BusTicket.Infrastructure.Persistence;
using BusTicket.Infrastructure.Persistence.Seed;
using BusTicket.Infrastructure.Tickets;
using BusTicket.Infrastructure.Time;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BusTicket.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Default";

    /// <summary>
    /// Registers persistence, Identity, JWT and token services. The host must also register an
    /// <see cref="ICurrentUser"/> implementation (the API reads it from the HTTP request).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        AddPersistence(services);
        AddIdentity(services);
        AddJwtAuthentication(services);
        AddPayments(services);

        services.AddSingleton<IClock, SystemClock>();

        return services;
    }

    private static void AddPayments(IServiceCollection services)
    {
        services.AddOptions<PaymentOptions>()
            .BindConfiguration(PaymentOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<FakePaymentGatewayOptions>()
            .BindConfiguration(FakePaymentGatewayOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddScoped<IConnectingPaymentGateway, RecordedSimulatedGateway>();
        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();

        // PLAN.md §6.1-g: the payment timeout must be shorter than the pending threshold, otherwise the
        // sweeper could release seats while a slow payment is still running.
        services.AddOptions<BookingSweeperOptions>()
            .BindConfiguration(BookingSweeperOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate<IOptions<PaymentOptions>>(
                (sweeper, payments) => sweeper.PendingTimeout > payments.Value.Timeout,
                "BookingSweeper:PendingTimeoutSeconds must be greater than Payments:TimeoutSeconds.")
            .ValidateOnStart();
        services.AddHostedService<BookingSweeperService>();

        // PLAN.md §5.3: the refund schedule comes from configuration and is checked at startup.
        services.AddOptions<RefundPolicyOptions>()
            .BindConfiguration(RefundPolicyOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<RefundPolicyOptions>, RefundPolicyOptionsValidator>();

        QuestPdfTicketGenerator.UseCommunityLicense();
        services.AddSingleton<ITicketPdfGenerator, QuestPdfTicketGenerator>();
    }

    /// <summary>
    /// Creates the data directory, enables WAL, applies migrations, seeds roles and the first PlatformAdmin,
    /// and in Development loads the demo data into an empty database.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync(cancellationToken);
    }

    private static void AddPersistence(IServiceCollection services)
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

            // The audit interceptor is scoped: it needs the caller of this request (PLAN.md §9).
            options.AddInterceptors(
                SqlitePragmaInterceptor.Instance,
                serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>());
        });

        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddScoped<ISecurityAuditLog, SecurityAuditLog>();

        services.AddScoped<IApplicationDbContext>(serviceProvider => serviceProvider.GetRequiredService<AppDbContext>());
        services.AddScoped<DatabaseInitializer>();

        services.AddOptions<DemoSeedOptions>().BindConfiguration(DemoSeedOptions.SectionName);
        services.AddScoped<DemoDataSeeder>();
    }

    private static void AddIdentity(IServiceCollection services)
    {
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                // PLAN.md §7: at least 10 characters, no character-class rules.
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;

                // 5 failed attempts lock the account for 10 minutes.
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

                // The email is the user name; email format is validated on the request DTO.
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = string.Empty;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager();

        services.AddOptions<RefreshTokenOptions>()
            .BindConfiguration(RefreshTokenOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<PlatformAdminSeedOptions>().BindConfiguration(PlatformAdminSeedOptions.SectionName);

        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IdentitySeeder>();
    }

    private static void AddJwtAuthentication(IServiceCollection services)
    {
        services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // Keep the short JWT claim names ("sub", "role", "company_id") as they are.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = jwt.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = AuthClaims.Subject,
                    RoleClaimType = AuthClaims.Role,
                };
            });
    }
}
