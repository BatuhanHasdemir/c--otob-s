using BusTicket.Domain.Common;

namespace BusTicket.Domain.Bookings;

/// <summary>A passenger's ticket for one seat, created when the booking is confirmed.</summary>
public sealed record TicketDraft(Guid TripSeatId, int SeatNumber, string PassengerName, Gender PassengerGender);

/// <summary>
/// One purchase attempt of 1–5 seats on a trip. Lifecycle: PendingPayment → Confirmed | Failed.
/// <see cref="Version"/> is a concurrency token (incremented on every transition), so the purchase's
/// confirmation and the expiry sweeper cannot both change the same booking.
/// </summary>
public sealed class Booking
{
    public const int IdempotencyKeyMaxLength = 100;
    public const int MaxPassengers = 5;
    public const int PassengerNameMinLength = 2;
    public const int PassengerNameMaxLength = 100;

    private readonly List<Ticket> _tickets = [];

    private Booking()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    /// <summary>Booking reference, assigned on confirmation.</summary>
    public string? Pnr { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TripId { get; private set; }

    public BookingStatus Status { get; private set; }

    public decimal TotalAmount { get; private set; }

    public string IdempotencyKey { get; private set; } = string.Empty;

    /// <summary>SHA-256 of the normalized request, to recognize a repeated request with the same key.</summary>
    public string RequestHash { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? ConfirmedAtUtc { get; private set; }

    /// <summary>Why a failed booking failed (e.g. "payment_declined"), so a repeated request gets the same answer.</summary>
    public string? FailureCode { get; private set; }

    public int Version { get; private set; }

    public IReadOnlyList<Ticket> Tickets => _tickets;

    public static Booking Start(
        Guid userId, Guid tripId, string idempotencyKey, string requestHash, decimal totalAmount, DateTime nowUtc)
    {
        if (userId == Guid.Empty || tripId == Guid.Empty)
        {
            throw new ArgumentException("User and trip are required.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestHash);
        if (totalAmount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalAmount), "Total amount must be positive.");
        }

        return new Booking
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TripId = tripId,
            Status = BookingStatus.PendingPayment,
            TotalAmount = totalAmount,
            IdempotencyKey = idempotencyKey,
            RequestHash = requestHash,
            CreatedAtUtc = nowUtc,
        };
    }

    /// <summary>PendingPayment → Confirmed: assigns the PNR and issues one active ticket per seat.</summary>
    public void Confirm(string pnr, IReadOnlyCollection<TicketDraft> tickets, decimal pricePerSeat, DateTime nowUtc)
    {
        EnsurePending();
        if (!BookingReference.IsWellFormed(pnr))
        {
            throw new ArgumentException("Malformed PNR.", nameof(pnr));
        }

        if (tickets.Count == 0 || tickets.Count > MaxPassengers || pricePerSeat * tickets.Count != TotalAmount)
        {
            throw new DomainException("invalid_tickets", "Tickets do not match the booking.");
        }

        Pnr = pnr;
        Status = BookingStatus.Confirmed;
        ConfirmedAtUtc = nowUtc;
        _tickets.AddRange(tickets.Select(t => Ticket.Issue(Id, t, pricePerSeat)));
        Version++;
    }

    /// <summary>PendingPayment → Failed (payment declined, gateway error, expired, trip unavailable).</summary>
    public void Fail(string failureCode)
    {
        EnsurePending();
        ArgumentException.ThrowIfNullOrWhiteSpace(failureCode);
        Status = BookingStatus.Failed;
        FailureCode = failureCode;
        Version++;
    }

    private void EnsurePending()
    {
        if (Status != BookingStatus.PendingPayment)
        {
            throw new DomainException("invalid_booking_transition", $"Booking is {Status}, not pending payment.");
        }
    }
}

/// <summary>
/// One seat of a confirmed booking. Lifecycle: Active → CancelledByPassenger (PLAN.md §5.3) or
/// CancelledByCompany (the trip was cancelled, §5.4). A cancelled ticket never becomes active again.
/// </summary>
public sealed class Ticket
{
    public const string NotActiveCode = "ticket_not_active";

    private Ticket()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    public Guid BookingId { get; private set; }

    public Guid TripSeatId { get; private set; }

    public int SeatNumber { get; private set; }

    public string PassengerName { get; private set; } = string.Empty;

    public Gender PassengerGender { get; private set; }

    /// <summary>The trip's price at the time of purchase.</summary>
    public decimal Price { get; private set; }

    public TicketStatus Status { get; private set; }

    public DateTime? CancelledAtUtc { get; private set; }

    public bool IsActive => Status == TicketStatus.Active;

    /// <summary>Active → CancelledByPassenger. The caller frees the seat and records the refund.</summary>
    public void CancelByPassenger(DateTime nowUtc) => Cancel(TicketStatus.CancelledByPassenger, nowUtc);

    /// <summary>Active → CancelledByCompany, when the company cancels the whole trip.</summary>
    public void CancelByCompany(DateTime nowUtc) => Cancel(TicketStatus.CancelledByCompany, nowUtc);

    internal static Ticket Issue(Guid bookingId, TicketDraft draft, decimal price)
    {
        var name = TextNormalizer.RequireName(
            draft.PassengerName, Booking.PassengerNameMinLength, Booking.PassengerNameMaxLength, "invalid_passenger_name");

        return new Ticket
        {
            Id = Guid.CreateVersion7(),
            BookingId = bookingId,
            TripSeatId = draft.TripSeatId,
            SeatNumber = draft.SeatNumber,
            PassengerName = name,
            PassengerGender = draft.PassengerGender,
            Price = price,
            Status = TicketStatus.Active,
        };
    }

    private void Cancel(TicketStatus status, DateTime nowUtc)
    {
        if (!IsActive)
        {
            throw new DomainException(NotActiveCode, $"Ticket {Id} is {Status}, not active.");
        }

        Status = status;
        CancelledAtUtc = nowUtc;
    }
}
