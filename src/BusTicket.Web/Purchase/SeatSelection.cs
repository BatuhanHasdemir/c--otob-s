using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Purchase;

/// <summary>One selected seat and the passenger who will sit there (filled in by the form).</summary>
public sealed class PassengerEntry(int seatNumber, GenderDto? requiredGender)
{
    public int SeatNumber { get; } = seatNumber;

    /// <summary>The only gender allowed on this seat (server-computed adjacent-seat rule), or null.</summary>
    public GenderDto? RequiredGender { get; internal set; } = requiredGender;

    public string FullName { get; set; } = string.Empty;

    public GenderDto? Gender { get; set; } = requiredGender;

    public bool Allows(GenderDto gender) => RequiredGender is null || RequiredGender == gender;
}

/// <summary>How a seat is drawn: CSS class, accessible label, and whether clicking it does anything.</summary>
public sealed record SeatView(string CssClass, string Label, bool IsClickable, bool IsSelected);

public enum ToggleResult
{
    Added,
    Removed,
    Unavailable,
    LimitReached,
}

/// <summary>
/// The seat map plus the user's selection. It only mirrors the rules for a helpful UI (the seat restriction
/// comes from the server's <c>RestrictedToGender</c>); the API evaluates them again on purchase.
/// </summary>
public sealed class SeatSelection
{
    private readonly List<PassengerEntry> _passengers = [];
    private Dictionary<int, SeatMapSeatDto> _seats = [];

    public SeatSelection(SeatMapDto map) => Map = Index(map);

    public SeatMapDto Map { get; private set; }

    /// <summary>Selected seats in seat-number order.</summary>
    public IReadOnlyList<PassengerEntry> Passengers => _passengers;

    public decimal Total => Map.Trip.Price * _passengers.Count;

    public bool IsFull => _passengers.Count >= ContractLimits.MaxPassengersPerBooking;

    public bool IsSelected(int seatNumber) => _passengers.Any(p => p.SeatNumber == seatNumber);

    public SeatView Describe(SeatMapSeatDto seat)
    {
        var number = seat.SeatNumber;
        if (seat.Status != SeatAvailability.Available)
        {
            return seat.OccupantGender switch
            {
                GenderDto.Female => new SeatView("seat--taken-female", $"Koltuk {number}: dolu (kadın yolcu)", false, false),
                GenderDto.Male => new SeatView("seat--taken-male", $"Koltuk {number}: dolu (erkek yolcu)", false, false),
                _ => new SeatView("seat--taken", $"Koltuk {number}: dolu", false, false),
            };
        }

        if (IsSelected(number))
        {
            return new SeatView("seat--selected", $"Koltuk {number}: seçili", true, true);
        }

        return seat.RestrictedToGender switch
        {
            GenderDto.Female => new SeatView(
                "seat--only-female", $"Koltuk {number}: boş, yalnızca kadın yolcu (erkek yolcu için seçilemez)", true, false),
            GenderDto.Male => new SeatView(
                "seat--only-male", $"Koltuk {number}: boş, yalnızca erkek yolcu (kadın yolcu için seçilemez)", true, false),
            _ => new SeatView("seat--free", $"Koltuk {number}: boş", true, false),
        };
    }

    public ToggleResult Toggle(int seatNumber)
    {
        var selected = _passengers.FindIndex(p => p.SeatNumber == seatNumber);
        if (selected >= 0)
        {
            _passengers.RemoveAt(selected);
            return ToggleResult.Removed;
        }

        if (!_seats.TryGetValue(seatNumber, out var seat) || seat.Status != SeatAvailability.Available)
        {
            return ToggleResult.Unavailable;
        }

        if (IsFull)
        {
            return ToggleResult.LimitReached;
        }

        var position = _passengers.FindIndex(p => p.SeatNumber > seatNumber);
        _passengers.Insert(position < 0 ? _passengers.Count : position, new PassengerEntry(seatNumber, seat.RestrictedToGender));
        return ToggleResult.Added;
    }

    /// <summary>
    /// Takes a fresh seat map (after a failed purchase): selected seats that are no longer available are dropped,
    /// the others keep the passenger details and pick up any new restriction.
    /// </summary>
    /// <returns>The dropped seat numbers.</returns>
    public IReadOnlyList<int> Reload(SeatMapDto map)
    {
        Map = Index(map);
        var dropped = new List<int>();
        foreach (var passenger in _passengers.ToList())
        {
            if (!_seats.TryGetValue(passenger.SeatNumber, out var seat) || seat.Status != SeatAvailability.Available)
            {
                _passengers.Remove(passenger);
                dropped.Add(passenger.SeatNumber);
            }
            else
            {
                passenger.RequiredGender = seat.RestrictedToGender;
            }
        }

        return dropped;
    }

    /// <summary>What still has to be fixed before buying, in Turkish; empty when the request can be sent.</summary>
    public IReadOnlyList<string> Problems()
    {
        if (_passengers.Count == 0)
        {
            return ["En az bir koltuk seçin."];
        }

        var problems = new List<string>();
        foreach (var passenger in _passengers)
        {
            var name = passenger.FullName.Trim();
            if (name.Length < ContractLimits.PersonNameMinLength || name.Length > ContractLimits.PersonNameMaxLength)
            {
                problems.Add($"Koltuk {passenger.SeatNumber}: yolcu adı {ContractLimits.PersonNameMinLength}-{ContractLimits.PersonNameMaxLength} karakter olmalı.");
            }

            if (passenger.Gender is not { } gender)
            {
                problems.Add($"Koltuk {passenger.SeatNumber}: cinsiyet seçin.");
            }
            else if (!passenger.Allows(gender))
            {
                problems.Add(RestrictionText(passenger.SeatNumber, passenger.RequiredGender!.Value));
            }
        }

        return problems;
    }

    public CreateBookingRequest ToRequest(string paymentToken) => new(
        Map.Trip.TripId,
        _passengers.Select(p => new PassengerRequest(p.SeatNumber, p.FullName.Trim(), p.Gender)).ToList(),
        paymentToken);

    public static string RestrictionText(int seatNumber, GenderDto requiredGender)
    {
        var occupant = Display.Gender(requiredGender).ToLower(Display.Turkish);
        return $"Koltuk {seatNumber}: yan koltukta {occupant} yolcu oturuyor; bu koltuğa yalnızca {occupant} yolcu oturabilir.";
    }

    private SeatMapDto Index(SeatMapDto map)
    {
        _seats = map.Seats.ToDictionary(s => s.SeatNumber);
        return map;
    }
}
