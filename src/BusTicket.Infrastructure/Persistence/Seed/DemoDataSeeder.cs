using BusTicket.Application.Abstractions;
using BusTicket.Application.Bookings;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BusTicket.Infrastructure.Persistence.Seed;

public sealed class DemoSeedOptions
{
    public const string SectionName = "Seed:Demo";

    /// <summary>Turned on in appsettings.Development.json; ignored outside the Development environment.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Secret: the password of every demo account, provided through user-secrets or the Seed__Demo__Password
    /// environment variable. Without it the demo data is not loaded.
    /// </summary>
    public string? Password { get; set; }
}

public enum DemoSeedOutcome
{
    Seeded,
    NotDevelopment,
    Disabled,
    PasswordMissing,
    DatabaseNotEmpty,
}

/// <summary>
/// Loads <see cref="DemoCatalog"/> at startup, once: only in the Development environment, only when
/// <c>Seed:Demo:Enabled</c> is on and a password is configured, and only into a database without companies
/// or demo accounts. Everything is written in one transaction, so a failed seed leaves nothing behind.
/// There is no HTTP request, so the audit log records these changes as made by the system.
/// </summary>
public sealed class DemoDataSeeder(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    IOptions<DemoSeedOptions> options,
    IHostEnvironment environment,
    IClock clock,
    IPnrGenerator pnrGenerator,
    ILogger<DemoDataSeeder> logger)
{
    public async Task<DemoSeedOutcome> SeedAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!environment.IsDevelopment())
        {
            if (settings.Enabled)
            {
                logger.LogWarning("Seed:Demo is enabled, but demo data is only loaded in the Development environment");
            }

            return DemoSeedOutcome.NotDevelopment;
        }

        if (!settings.Enabled)
        {
            return DemoSeedOutcome.Disabled;
        }

        if (string.IsNullOrWhiteSpace(settings.Password))
        {
            logger.LogWarning("Seed:Demo:Password is not configured; demo data was not loaded");
            return DemoSeedOutcome.PasswordMissing;
        }

        var now = clock.UtcNow;
        var catalog = DemoCatalog.Build(now);
        if (await HasDataAsync(catalog, cancellationToken))
        {
            logger.LogInformation("The database already has companies or demo accounts; demo data was not loaded");
            return DemoSeedOutcome.DatabaseNotEmpty;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        db.Companies.AddRange(catalog.Companies);
        db.BusTypes.AddRange(catalog.BusTypes);
        db.Buses.AddRange(catalog.Buses);
        db.Trips.AddRange(catalog.Trips);
        await db.SaveChangesAsync(cancellationToken);

        var userIds = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var account in catalog.Accounts)
        {
            userIds[account.Email] = await CreateUserAsync(account, settings.Password, now);
        }

        var pnrs = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < catalog.Bookings.Count; i++)
        {
            var booking = catalog.Bookings[i];
            AddConfirmedBooking(userIds[booking.Email], booking, $"demo-seed-{i + 1}", NewPnr(pnrs), now);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Demo data loaded: {Companies} companies, {Trips} trips, {Accounts} accounts, {Bookings} bookings",
            catalog.Companies.Count, catalog.Trips.Count, catalog.Accounts.Count, catalog.Bookings.Count);
        return DemoSeedOutcome.Seeded;
    }

    private async Task<bool> HasDataAsync(DemoCatalog catalog, CancellationToken cancellationToken)
    {
        if (await db.Companies.AnyAsync(cancellationToken))
        {
            return true;
        }

        var emails = catalog.Accounts.Select(a => userManager.NormalizeEmail(a.Email)).ToList();
        return await db.Users.AnyAsync(u => emails.Contains(u.NormalizedEmail!), cancellationToken);
    }

    private async Task<Guid> CreateUserAsync(DemoAccount account, string password, DateTime now)
    {
        var user = new ApplicationUser
        {
            Id = Guid.CreateVersion7(),
            UserName = account.Email,
            Email = account.Email,
            FullName = account.FullName,
            CompanyId = account.CompanyId,
            IsActive = true,
            CreatedAtUtc = now,
        };

        EnsureSucceeded(await userManager.CreateAsync(user, password), $"create {account.Email}");
        EnsureSucceeded(await userManager.AddToRoleAsync(user, account.Role), $"assign the {account.Role} role");
        return user.Id;
    }

    /// <summary>
    /// The purchase flow of BookingService without the payment gateway: rule check, seat claim, payment,
    /// confirmation with tickets, seats sold.
    /// </summary>
    private void AddConfirmedBooking(Guid userId, DemoBooking demo, string idempotencyKey, string pnr, DateTime now)
    {
        var trip = demo.Trip;
        var requests = demo.Passengers.Select(p => new SeatRequest(p.SeatNumber, p.Gender)).ToList();
        var check = SeatSelectionPolicy.Evaluate(
            trip.Seats.Select(s => new SeatSnapshot(s.SeatNumber, s.AdjacentSeatNumber, s.IsTaken, s.OccupantGender)).ToList(),
            requests);
        if (!check.IsAllowed)
        {
            throw new InvalidOperationException($"A demo booking breaks the seat rules (trip {trip.Id}).");
        }

        var requestHash = BookingRequestHash.Compute(
            trip.Id, demo.Passengers.Select(p => (p.SeatNumber, p.Gender, p.FullName)));
        var booking = Booking.Start(userId, trip.Id, idempotencyKey, requestHash, trip.Price * requests.Count, now);
        var seats = SeatClaims.Claim(booking.Id, trip.Seats, requests);

        var tickets = seats
            .Select((seat, i) => new TicketDraft(seat.Id, seat.SeatNumber, demo.Passengers[i].FullName, demo.Passengers[i].Gender))
            .ToList();
        booking.Confirm(pnr, tickets, booking.TotalAmount / seats.Count, now);
        foreach (var seat in seats)
        {
            seat.MarkSold(booking.Id);
        }

        db.Bookings.Add(booking);
        db.Payments.Add(Payment.Succeeded(booking.Id, booking.TotalAmount, $"seed_ch_{Guid.NewGuid():N}", now));
    }

    /// <summary>The database has no bookings yet (it has no trips), so only this run's PNRs can collide.</summary>
    private string NewPnr(HashSet<string> used)
    {
        while (true)
        {
            var candidate = pnrGenerator.Generate();
            if (used.Add(candidate))
            {
                return candidate;
            }
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            // Error codes only: descriptions could echo configuration values.
            throw new InvalidOperationException(
                $"Demo seeding failed to {operation}: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        }
    }
}
