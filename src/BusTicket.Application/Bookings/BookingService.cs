using BusTicket.Application.Abstractions;
using BusTicket.Application.Common;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Bookings;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BusTicket.Contracts.Common;

namespace BusTicket.Application.Bookings;

public sealed record PurchaseResult(BookingDto Booking, bool Replayed);

public interface IBookingService
{
    /// <summary>
    /// PLAN.md §6: validate → rules → claim (TX-1) → charge (no transaction) → confirm (TX-2) or release.
    /// Idempotent per (user, key): a repeated request gets the first outcome.
    /// </summary>
    Task<PurchaseResult> PurchaseAsync(string idempotencyKey, CreateBookingRequest request, CancellationToken cancellationToken);

    /// <summary>The caller's bookings, newest first.</summary>
    Task<IReadOnlyList<BookingDto>> ListMineAsync(CancellationToken cancellationToken);

    /// <summary>A confirmed booking of the caller; anyone else's booking is 404.</summary>
    Task<BookingDto> GetByPnrAsync(string pnr, CancellationToken cancellationToken);
}

public sealed class BookingService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IPaymentGateway paymentGateway,
    IPnrGenerator pnrGenerator,
    RefundExecutor refunds,
    IOptions<PaymentOptions> paymentOptions,
    ILogger<BookingService> logger) : IBookingService
{
    private const int MaxPnrAttempts = 10;

    public async Task<PurchaseResult> PurchaseAsync(
        string idempotencyKey, CreateBookingRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new AppException(ErrorKind.Unauthorized, ErrorCodes.Unauthorized, "Authentication is required.");
        var key = idempotencyKey.Trim();
        var tripId = request.TripId!.Value;
        var passengers = request.Passengers
            .Select(p => (p.SeatNumber, Gender: p.Gender!.Value.ToDomain(), FullName: TextNormalizer.RequireName(
                p.FullName, Booking.PassengerNameMinLength, Booking.PassengerNameMaxLength, "invalid_passenger_name")))
            .ToList();
        var requestHash = BookingRequestHash.Compute(tripId, passengers);

        // §6.2: an earlier request with the same key decides the answer.
        var earlier = await FindByKeyAsync(userId, key, cancellationToken);
        if (earlier is not null)
        {
            return await ReplayAsync(earlier, requestHash, cancellationToken);
        }

        // 1. Validation: the trip must still be bookable.
        var now = clock.UtcNow;
        var trip = await LoadBookableTripAsync(tripId, now, cancellationToken);

        // 2. Rules (pure domain): seats exist, are available, and respect the adjacent-seat gender rule.
        var seatRequests = passengers.Select(p => new SeatRequest(p.SeatNumber, p.Gender)).ToList();
        var seats = await db.TripSeats.Where(s => s.TripId == trip.Id).ToListAsync(cancellationToken);
        EnsureSelectionAllowed(seats, seatRequests);

        // 3. TX-1: claim the seats (and touch their neighbours) and create the booking in one SaveChanges.
        var booking = Booking.Start(userId, trip.Id, key, requestHash, trip.Price * seatRequests.Count, now);
        db.Bookings.Add(booking);
        SeatClaims.Claim(booking.Id, seats, seatRequests);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another purchase changed a requested seat or its neighbour first (§6.1-a/b): nothing was claimed.
            throw SeatUnavailable(seatRequests.Select(r => r.SeatNumber));
        }
        catch (DbUpdateException exception) when (exception is not DbUpdateConcurrencyException)
        {
            // The (user, key) unique index: the same request is being processed concurrently.
            db.ChangeTracker.Clear();
            var concurrent = await FindByKeyAsync(userId, key, CancellationToken.None);
            if (concurrent is null)
            {
                throw;
            }

            return await ReplayAsync(concurrent, requestHash, CancellationToken.None);
        }

        // From here on the client's cancellation is ignored: a disconnect must not leave seats pending
        // or a charge unrecorded. The sweeper is the safety net if the process itself dies (§6.1-g).
        var names = passengers.ToDictionary(p => p.SeatNumber, p => p.FullName);
        var charge = await ChargeAsync(booking, request.PaymentToken);
        return charge.Succeeded
            ? await ConfirmAsync(booking.Id, names, charge.GatewayReference!)
            : await FailAsync(booking.Id, charge);
    }

    public async Task<IReadOnlyList<BookingDto>> ListMineAsync(CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var ids = await db.Bookings
            .Where(b => b.UserId == userId && !db.ConnectingPurchaseLegs.Any(l => l.BookingId == b.Id))
            .OrderByDescending(b => b.CreatedAtUtc)
            .Select(b => b.Id)
            .ToListAsync(cancellationToken);

        return await LoadDtosAsync(ids, cancellationToken);
    }

    public async Task<BookingDto> GetByPnrAsync(string pnr, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var normalized = BookingReference.Normalize(pnr);
        var id = BookingReference.IsWellFormed(normalized)
            ? await db.Bookings
                .Where(b => b.Pnr == normalized && b.UserId == userId)
                .Select(b => (Guid?)b.Id)
                .SingleOrDefaultAsync(cancellationToken)
            : null;

        return id is { } bookingId
            ? (await LoadDtosAsync([bookingId], cancellationToken))[0]
            : throw AppException.NotFound("Booking not found.");
    }

    // ------------------------------------------------------------------ steps of the purchase

    private async Task<Trip> LoadBookableTripAsync(Guid tripId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        // Passengers have no company: the isolation filter is bypassed on purpose to read any company's trip.
        var trip = await db.Trips
            .IgnoreQueryFilters([QueryFilters.CompanyIsolation])
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tripId, cancellationToken)
            ?? throw AppException.NotFound("Trip not found.");

        var companyActive = await db.Companies.AnyAsync(c => c.Id == trip.CompanyId && c.IsActive, cancellationToken);
        if (trip.Status != TripStatus.Scheduled || !companyActive)
        {
            throw AppException.Conflict(ErrorCodes.TripUnavailable, "The trip is not available for sale.");
        }

        if (trip.DepartureUtc <= nowUtc)
        {
            throw AppException.BusinessRule(ErrorCodes.TripDeparted, "The trip has already departed.");
        }

        return trip;
    }

    internal static void EnsureSelectionAllowed(IReadOnlyCollection<TripSeat> seats, IReadOnlyCollection<SeatRequest> requests)
    {
        var result = SeatSelectionPolicy.Evaluate(
            seats.Select(s => new SeatSnapshot(s.SeatNumber, s.AdjacentSeatNumber, s.IsTaken, s.OccupantGender)).ToList(),
            requests);

        if (result.MissingSeats.Count > 0)
        {
            throw AppException.BusinessRule(
                ErrorCodes.SeatNotFound, "A requested seat does not exist on this trip.", SeatNumbers(result.MissingSeats));
        }

        if (result.UnavailableSeats.Count > 0)
        {
            throw SeatUnavailable(result.UnavailableSeats);
        }

        if (result.GenderViolations.Count > 0)
        {
            throw AppException.BusinessRule(
                ErrorCodes.GenderRuleViolation,
                "A neighbouring seat is taken by a passenger of the other gender.",
                SeatNumbers(result.GenderViolations));
        }
    }

    private async Task<ChargeOutcome> ChargeAsync(Booking booking, string paymentToken)
    {
        using var timeout = new CancellationTokenSource(paymentOptions.Value.Timeout);
        try
        {
            var result = await paymentGateway.ChargeAsync(
                new ChargeRequest(booking.Id, booking.TotalAmount, paymentToken), timeout.Token);

            return result.Succeeded && !string.IsNullOrWhiteSpace(result.GatewayReference)
                ? ChargeOutcome.Success(result.GatewayReference)
                : ChargeOutcome.Declined(result.FailureCode ?? ErrorCodes.PaymentDeclined);
        }
        catch (Exception exception)
        {
            // §6.1-e: a gateway failure or timeout is a failed payment. The token is never logged.
            logger.LogWarning(exception, "Payment gateway failed for booking {BookingId}", booking.Id);
            return ChargeOutcome.GatewayError();
        }
    }

    /// <summary>
    /// TX-2 (§6 step 5, §6.1-f). Under the write lock the booking and trip are read again: if the sweeper
    /// expired the booking or the trip became unavailable while the payment ran, the successful payment
    /// is recorded and refunded in full instead of confirming.
    /// </summary>
    private async Task<PurchaseResult> ConfirmAsync(
        Guid bookingId, IReadOnlyDictionary<int, string> passengerNames, string gatewayReference)
    {
        db.ChangeTracker.Clear();
        var now = clock.UtcNow;
        Refund? compensation;
        string? brokenCode;

        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken.None))
        {
            var booking = await db.Bookings.SingleAsync(b => b.Id == bookingId, CancellationToken.None);
            var trip = await db.Trips
                .IgnoreQueryFilters([QueryFilters.CompanyIsolation])
                .AsNoTracking()
                .SingleAsync(t => t.Id == booking.TripId, CancellationToken.None);
            var companyActive = await db.Companies.AnyAsync(c => c.Id == trip.CompanyId && c.IsActive, CancellationToken.None);

            var payment = Payment.Succeeded(booking.Id, booking.TotalAmount, gatewayReference, now);
            db.Payments.Add(payment);

            var seats = await db.TripSeats
                .Where(s => s.BookingId == booking.Id && s.Status == TripSeatStatus.Pending)
                .OrderBy(s => s.SeatNumber)
                .ToListAsync(CancellationToken.None);

            // Defence in depth: with the Version token a claimed seat cannot be lost, but if it ever were,
            // the payment is refunded instead of confirming an incomplete booking.
            brokenCode = booking.Status != BookingStatus.PendingPayment ? ErrorCodes.BookingExpired
                : !trip.IsBookable(now) || !companyActive ? ErrorCodes.TripUnavailable
                : seats.Count != passengerNames.Count ? ErrorCodes.BookingExpired
                : null;

            if (brokenCode is null)
            {
                var tickets = seats
                    .Select(s => new TicketDraft(s.Id, s.SeatNumber, passengerNames[s.SeatNumber], s.OccupantGender!.Value))
                    .ToList();

                booking.Confirm(await GenerateUniquePnrAsync(), tickets, booking.TotalAmount / seats.Count, now);
                foreach (var seat in seats)
                {
                    seat.MarkSold(booking.Id);
                }

                compensation = null;
            }
            else
            {
                if (booking.Status == BookingStatus.PendingPayment)
                {
                    booking.Fail(brokenCode);
                    await ReleaseSeatsAsync(booking.Id);
                }

                compensation = Refund.Compensation(payment, now);
                db.Refunds.Add(compensation);
            }

            await db.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
        }

        if (compensation is not null)
        {
            await refunds.CompleteAsync([new PendingRefund(compensation, gatewayReference)]);
            throw AppException.Conflict(
                brokenCode!,
                brokenCode == ErrorCodes.BookingExpired
                    ? "The booking expired before the payment completed; the payment was refunded in full."
                    : "The trip is no longer available; the payment was refunded in full.");
        }

        return new PurchaseResult((await LoadDtosAsync([bookingId], CancellationToken.None))[0], Replayed: false);
    }

    /// <summary>§6 step 6: record the failed payment and give the seats back.</summary>
    private async Task<PurchaseResult> FailAsync(Guid bookingId, ChargeOutcome charge)
    {
        db.ChangeTracker.Clear();
        var now = clock.UtcNow;

        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken.None))
        {
            var booking = await db.Bookings.SingleAsync(b => b.Id == bookingId, CancellationToken.None);
            db.Payments.Add(charge.IsGatewayError
                ? Payment.Failed(booking.Id, booking.TotalAmount, charge.FailureCode, now)
                : Payment.Declined(booking.Id, booking.TotalAmount, charge.FailureCode, now));

            // The sweeper may already have expired it; the payment outcome is recorded either way.
            if (booking.Status == BookingStatus.PendingPayment)
            {
                booking.Fail(charge.FailureCode);
                await ReleaseSeatsAsync(booking.Id);
            }

            await db.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
        }

        throw ErrorForFailure(charge.FailureCode);
    }

    private async Task ReleaseSeatsAsync(Guid bookingId)
    {
        var seats = await db.TripSeats
            .Where(s => s.BookingId == bookingId && s.Status == TripSeatStatus.Pending)
            .ToListAsync(CancellationToken.None);
        foreach (var seat in seats)
        {
            seat.Release(bookingId);
        }
    }

    /// <summary>Runs under TX-2's write lock, so the uniqueness check cannot race.</summary>
    private async Task<string> GenerateUniquePnrAsync()
    {
        for (var attempt = 0; attempt < MaxPnrAttempts; attempt++)
        {
            var candidate = pnrGenerator.Generate();
            if (!await db.Bookings.AnyAsync(b => b.Pnr == candidate, CancellationToken.None))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not generate a unique PNR.");
    }

    // ------------------------------------------------------------------ idempotency

    private Task<Booking?> FindByKeyAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        db.Bookings.AsNoTracking().SingleOrDefaultAsync(b => b.UserId == userId && b.IdempotencyKey == key, cancellationToken);

    private async Task<PurchaseResult> ReplayAsync(Booking earlier, string requestHash, CancellationToken cancellationToken)
    {
        if (earlier.RequestHash != requestHash)
        {
            throw AppException.BusinessRule(
                ErrorCodes.IdempotencyKeyReuse, "This Idempotency-Key was already used for a different request.");
        }

        return earlier.Status switch
        {
            BookingStatus.PendingPayment => throw AppException.Conflict(
                ErrorCodes.RequestInProgress, "A request with this Idempotency-Key is still being processed."),
            BookingStatus.Confirmed => new PurchaseResult((await LoadDtosAsync([earlier.Id], cancellationToken))[0], Replayed: true),
            _ => throw ErrorForFailure(earlier.FailureCode),
        };
    }

    private static AppException ErrorForFailure(string? failureCode) => failureCode switch
    {
        ErrorCodes.PaymentDeclined or ErrorCodes.PaymentInsufficientFunds =>
            new AppException(ErrorKind.PaymentDeclined, failureCode, "The payment was declined."),
        ErrorCodes.PaymentGatewayError =>
            new AppException(ErrorKind.ExternalServiceFailure, failureCode, "The payment service could not process the payment."),
        ErrorCodes.TripUnavailable =>
            AppException.Conflict(failureCode, "The trip is no longer available."),
        _ => AppException.Conflict(ErrorCodes.BookingExpired, "The booking expired before it could be completed."),
    };

    // ------------------------------------------------------------------ helpers

    private Guid RequireUserId() =>
        currentUser.UserId ?? throw new AppException(ErrorKind.Unauthorized, ErrorCodes.Unauthorized, "Authentication is required.");

    private static AppException SeatUnavailable(IEnumerable<int> seatNumbers) =>
        AppException.Conflict(ErrorCodes.SeatUnavailable, "A requested seat is no longer available.", SeatNumbers(seatNumbers));

    private static Dictionary<string, object?> SeatNumbers(IEnumerable<int> seatNumbers) =>
        new() { ["seatNumbers"] = seatNumbers.Order().ToList() };

    private async Task<IReadOnlyList<BookingDto>> LoadDtosAsync(IReadOnlyCollection<Guid> bookingIds, CancellationToken cancellationToken)
    {
        var bookings = await db.Bookings
            .AsNoTracking()
            .Include(b => b.Tickets)
            .Where(b => bookingIds.Contains(b.Id))
            .ToListAsync(cancellationToken);

        // A passenger's bookings span companies: the isolation filter is bypassed on purpose.
        var tripIds = bookings.Select(b => b.TripId).Distinct().ToList();
        var trips = (await (
                from trip in db.Trips.IgnoreQueryFilters([QueryFilters.CompanyIsolation])
                where tripIds.Contains(trip.Id)
                join company in db.Companies on trip.CompanyId equals company.Id
                join origin in db.Cities on trip.OriginCityId equals origin.Id
                join destination in db.Cities on trip.DestinationCityId equals destination.Id
                select new { trip.Id, CompanyName = company.Name, Origin = origin.Name, Destination = destination.Name, trip.DepartureUtc, trip.ArrivalUtc, trip.Status })
            .ToListAsync(cancellationToken))
            .ToDictionary(
                t => t.Id,
                t => new BookingTripDto(t.Id, t.CompanyName, t.Origin, t.Destination, t.DepartureUtc, t.ArrivalUtc, t.Status.ToDto()));

        // At most one refund per ticket (unique index); compensation refunds have no ticket.
        var ticketIds = bookings.SelectMany(b => b.Tickets).Select(t => (Guid?)t.Id).ToList();
        var refunds = await db.Refunds
            .AsNoTracking()
            .Where(r => r.TicketId != null && ticketIds.Contains(r.TicketId))
            .ToDictionaryAsync(r => r.TicketId!.Value, cancellationToken);

        var byId = bookings.ToDictionary(b => b.Id);
        return bookingIds.Select(id => byId[id]).Select(b => new BookingDto(
            b.Id,
            b.Pnr,
            b.Status.ToDto(),
            b.TotalAmount,
            b.CreatedAtUtc,
            b.ConfirmedAtUtc,
            trips[b.TripId],
            b.Tickets
                .OrderBy(t => t.SeatNumber)
                .Select(t => new TicketDto(
                    t.Id,
                    t.SeatNumber,
                    t.PassengerName,
                    t.PassengerGender.ToDto(),
                    t.Price,
                    t.Status.ToDto(),
                    t.CancelledAtUtc,
                    refunds.GetValueOrDefault(t.Id)?.ToDto()))
                .ToList())).ToList();
    }

    private sealed record ChargeOutcome(bool Succeeded, string? GatewayReference, string FailureCode, bool IsGatewayError)
    {
        public static ChargeOutcome Success(string gatewayReference) => new(true, gatewayReference, string.Empty, false);

        public static ChargeOutcome Declined(string failureCode) => new(false, null, failureCode, false);

        public static ChargeOutcome GatewayError() => new(false, null, ErrorCodes.PaymentGatewayError, true);
    }
}
