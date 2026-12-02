namespace BusTicket.Domain.Bookings;

public enum BookingStatus
{
    PendingPayment,
    Confirmed,
    Failed,
}

public enum TicketStatus
{
    Active,
    CancelledByPassenger,
    CancelledByCompany,
}

public enum PaymentStatus
{
    Succeeded,
    Declined,
    Failed,
}

public enum RefundStatus
{
    Pending,
    Succeeded,
    Failed,
}

public enum RefundReason
{
    PassengerCancellation,
    TripCancellation,
    Compensation,
}
