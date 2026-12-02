using BusTicket.Domain.Common;

namespace BusTicket.Domain.Bookings;

/// <summary>One requested seat and the gender of the passenger who will sit there.</summary>
public sealed record SeatRequest(int SeatNumber, Gender Gender);

/// <summary>What the policy needs to know about a seat of the trip.</summary>
public sealed record SeatSnapshot(int SeatNumber, int? AdjacentSeatNumber, bool IsTaken, Gender? OccupantGender);

public sealed record SeatSelectionResult(
    IReadOnlyList<int> MissingSeats,
    IReadOnlyList<int> UnavailableSeats,
    IReadOnlyList<int> GenderViolations)
{
    public bool IsAllowed => MissingSeats.Count == 0 && UnavailableSeats.Count == 0 && GenderViolations.Count == 0;
}

/// <summary>
/// PLAN.md §5.1, pure function. "Taken" means pending or sold. For every requested seat S (passenger
/// gender g) with a neighbour N:
/// <list type="bullet">
/// <item>N requested in the same booking → allowed (family / friends);</item>
/// <item>N taken and N's occupant gender ≠ g → violation;</item>
/// <item>otherwise allowed. A seat without a neighbour has no rule.</item>
/// </list>
/// Applied only at purchase time; the server always evaluates it, the client only shows it.
/// </summary>
public static class SeatSelectionPolicy
{
    public const string GenderRuleCode = "gender_rule_violation";

    public static SeatSelectionResult Evaluate(
        IReadOnlyCollection<SeatSnapshot> tripSeats, IReadOnlyCollection<SeatRequest> requests)
    {
        var seatsByNumber = tripSeats.ToDictionary(s => s.SeatNumber);
        var requestedNumbers = requests.Select(r => r.SeatNumber).ToHashSet();
        var missing = new List<int>();
        var unavailable = new List<int>();
        var violations = new List<int>();

        foreach (var request in requests.OrderBy(r => r.SeatNumber))
        {
            if (!seatsByNumber.TryGetValue(request.SeatNumber, out var seat))
            {
                missing.Add(request.SeatNumber);
                continue;
            }

            if (seat.IsTaken)
            {
                unavailable.Add(request.SeatNumber);
                continue;
            }

            if (seat.AdjacentSeatNumber is { } neighbourNumber
                && !requestedNumbers.Contains(neighbourNumber)
                && seatsByNumber.TryGetValue(neighbourNumber, out var neighbour)
                && neighbour.IsTaken
                && neighbour.OccupantGender != request.Gender)
            {
                violations.Add(request.SeatNumber);
            }
        }

        return new SeatSelectionResult(missing, unavailable, violations);
    }

    /// <summary>
    /// The same rule seen from one available seat: the only gender that may take it (the occupant gender of
    /// its taken neighbour), or null when anyone may. Lets the seat map show "women only" / "men only"
    /// without the client re-implementing the rule. Taken seats return null (they cannot be taken at all).
    /// </summary>
    public static Gender? RequiredGender(SeatSnapshot seat, IReadOnlyDictionary<int, SeatSnapshot> seatsByNumber) =>
        !seat.IsTaken
        && seat.AdjacentSeatNumber is { } neighbourNumber
        && seatsByNumber.TryGetValue(neighbourNumber, out var neighbour)
        && neighbour.IsTaken
            ? neighbour.OccupantGender
            : null;
}
