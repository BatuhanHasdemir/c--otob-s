using System.Net;
using System.Text.Json;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Api;
using Microsoft.JSInterop;

namespace BusTicket.Web.Purchase;

public sealed class JourneyPassenger
{
    public string Name { get; set; } = "";
    public GenderDto? Gender { get; set; }
    public int?[] Seats { get; } = new int?[2];
}

public sealed record CheckoutProblem(int Passenger, int? Map, string Message);

public sealed class JourneyForm(SeatMapDto first, SeatMapDto second)
{
    private readonly List<JourneyPassenger> _rows = [new()];
    public IReadOnlyList<JourneyPassenger> Rows => _rows;
    public SeatSelection[] Maps { get; } = [new(first), new(second)];
    public decimal Total => Maps.Sum(m => m.Map.Trip.Price) * Rows.Count;

    public void Resize(int count)
    {
        if (count is < 1 or > ContractLimits.MaxPassengersPerBooking)
            throw new ArgumentOutOfRangeException(nameof(count));
        while (_rows.Count < count)
            _rows.Add(new());
        while (_rows.Count > count)
        {
            for (var leg = 0; leg < 2; leg++)
                if (_rows[^1].Seats[leg] is int seat)
                    Maps[leg].Toggle(seat);
            _rows.RemoveAt(_rows.Count - 1);
        }
    }

    // The sorted SeatSelection list is a view of one bus. Only the row owns the pair.
    public string? Select(int passenger, int leg, int number)
    {
        var row = Rows[passenger];
        var map = Maps[leg];
        var previous = row.Seats[leg];
        if (previous != number && map.IsSelected(number))
            return "Bu koltuk başka bir yolcuya atanmış.";
        var seat = map.Map.Seats.FirstOrDefault(s => s.SeatNumber == number);
        if (seat is not { Status: SeatAvailability.Available })
            return "Bu koltuk artık müsait değil.";
        if (previous != number && seat.RestrictedToGender is { } required && row.Gender != required)
            return SeatSelection.RestrictionText(number, required);

        if (previous.HasValue)
            map.Toggle(previous.Value);
        row.Seats[leg] = previous == number ? null : number;
        if (row.Seats[leg].HasValue)
            map.Toggle(number);
        return null;
    }

    public void Reload(int leg, SeatMapDto fresh)
    {
        var map = Maps[leg];
        map.Reload(fresh);
        foreach (var row in Rows)
            if (row.Seats[leg] is int number &&
                !map.Passengers.Any(p => p.SeatNumber == number && (row.Gender is null || p.Allows(row.Gender.Value))))
                Clear(row, leg);
    }

    private void Clear(JourneyPassenger row, int leg)
    {
        if (row.Seats[leg] is int number && Maps[leg].IsSelected(number))
            Maps[leg].Toggle(number);
        row.Seats[leg] = null;
    }

    public CheckoutProblem? Validate()
    {
        for (var i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            if (row.Name.Trim().Length is < ContractLimits.PersonNameMinLength or > ContractLimits.PersonNameMaxLength)
                return new(i, null, $"Ad soyad {ContractLimits.PersonNameMinLength}–{ContractLimits.PersonNameMaxLength} karakter olmalı.");
            if (row.Gender is null)
                return new(i, null, "Cinsiyet seçin.");
            for (var leg = 0; leg < 2; leg++)
            {
                var entry = Maps[leg].Passengers.SingleOrDefault(p => p.SeatNumber == row.Seats[leg]);
                if (entry is null)
                    return new(i, leg, $"{leg + 1}. ayak için koltuk seçin.");
                if (!entry.Allows(row.Gender.Value))
                    return new(i, leg, SeatSelection.RestrictionText(entry.SeatNumber, entry.RequiredGender!.Value));
            }
        }
        return null;
    }

    public CreateConnectingPurchaseRequest Request(string token)
    {
        if (Validate() is not null)
            throw new InvalidOperationException();
        return new(Review(Maps[0].Map.Trip), Review(Maps[1].Map.Trip),
            Rows.Select(r => new ConnectingPassengerRequest(r.Name.Trim(), r.Gender!.Value,
                r.Seats[0]!.Value, r.Seats[1]!.Value)).ToList(), token);
    }

    private static ReviewedLeg Review(TripSummaryDto trip) => new(trip.TripId, trip.OriginCityId, trip.DestinationCityId,
        trip.DepartureUtc, trip.ArrivalUtc, trip.Price);
}

public static class JourneyDisplay
{
    public const string Policy = "İptal yalnız seçilen bileti etkiler. Diğer ayak ve diğer yolcuların biletleri değişmez. " +
        "Firma seferi iptal ederse yalnız o seferin aktif biletleri için tam iade yapılır. " +
        "Diğer ayağı kendiniz iptal ederseniz kalkışa kalan süreye göre kısmi iade alabilir veya hiç iade alamayabilirsiniz.";

    public static bool Confirmed(ConnectingPurchaseDto purchase) =>
        purchase.State == "Confirmed" && purchase.Legs.Count == 2 &&
        purchase.Legs.All(l => l.Booking is { Status: BookingStatusDto.Confirmed, Pnr.Length: > 0, Tickets.Count: > 0 }) &&
        purchase.Legs[0].Booking!.Pnr != purchase.Legs[1].Booking!.Pnr;

    public static string Status(ConnectingPurchaseDto purchase) => purchase.State switch
    {
        "Confirmed" when Confirmed(purchase) => "İki rezervasyon da onaylandı. Güncel bilet durumlarını aşağıda görebilirsiniz.",
        "Pending" when purchase.PaymentStatus == "Succeeded" => "Ödeme alındı. Bilet onayı bekleniyor.",
        "Pending" when purchase.PaymentStatus == "Declined" => "Ödeme reddedildi. İşlem kapatılıyor.",
        "Declined" => purchase.FailureCode == ErrorCodes.PaymentInsufficientFunds
            ? "Yetersiz bakiye nedeniyle ödeme reddedildi." : "Ödeme reddedildi. Bilet oluşturulmadı.",
        "Expired" => "Süre doldu. Ödeme alınmadı.",
        "CompensationPending" => "Bilet oluşturulamadı. Tam iade işleniyor.",
        "Compensated" => "Bilet oluşturulamadı. Tutarın tamamı iade edildi.",
        "CompensationFailed" => $"Tam iade yapılamadı. Destek için işlem numarası {purchase.PurchaseId}",
        _ => "Sonuç bekleniyor. Yeni ödeme başlatmadan durumu kontrol edin.",
    };

    public static string Remaining(ConnectingPurchaseDto purchase, TicketDto cancelled) =>
        string.Join(" ", purchase.Legs.Select(l =>
        {
            var valid = l.Booking!.Tickets.Where(t => t.TicketId != cancelled.TicketId && t.Status == TicketStatusDto.Active)
                .Select(t => $"{t.PassengerName} (koltuk {t.SeatNumber})").ToList();
            return $"{l.Position}. ayak ({l.Booking.Pnr}) için kalan geçerli biletler: " +
                (valid.Count == 0 ? "yok" : string.Join(", ", valid)) + ".";
        }));
}

// One unresolved intent per user and ordered trip pair in this tab. Never persist the form.
public sealed class JourneyAttempt(BusTicketApi api, IJSRuntime js, Guid user, Guid first, Guid second,
    Func<bool> isCurrent)
{
    private readonly string _slot = $"connection:{user:N}:{first:N}:{second:N}";
    private string? _key;
    private Guid? _id;
    private CreateConnectingPurchaseRequest? _sent;
    public bool Busy { get; private set; }
    public bool Started => _key is not null;
    public ConnectingPurchaseDto? Result { get; private set; }
    public bool CanRetry => _sent is not null && (Result is null or { State: "Pending", PaymentStatus: "Unrecorded" });
    public bool CanRestart => Result?.State is "Expired" or "Declined" or "Compensated" ||
        (Result is not null && JourneyDisplay.Confirmed(Result));
    public bool Reused { get; private set; }
    public bool Missing { get; private set; }

    private void EnsureCurrent(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!isCurrent())
            throw new OperationCanceledException(ct);
    }

    public async Task RestoreAsync(CancellationToken ct)
    {
        var saved = await js.InvokeAsync<string?>("sessionStorage.getItem", ct, [_slot]);
        if (saved is null)
            return;
        EnsureCurrent(ct);
        var parts = saved.Split('|');
        _key = Guid.ParseExact(parts[0], "N").ToString("N");
        _id = parts.Length == 2 ? Guid.ParseExact(parts[1], "N") : null;
        await LookupAsync(ct);
    }

    public async Task ResetAsync(CancellationToken ct)
    {
        if (!CanRestart || Busy)
            return;
        await RemoveAsync(ct);
        _sent = null;
        _key = null;
        _id = null;
        Result = null;
        Reused = false;
    }

    public async Task LookupAsync(CancellationToken ct)
    {
        if (Busy || !Started)
            return;
        Busy = true;
        try { await ReadAsync(ct); }
        finally { Busy = false; }
    }

    private async Task ReadAsync(CancellationToken ct)
    {
        EnsureCurrent(ct);
        Missing = false;
        try
        {
            var value = _id.HasValue ? await api.GetConnectingPurchaseAsync(_id.Value, ct)
                : await api.GetConnectingPurchaseByKeyAsync(_key!, ct);
            await AcceptAsync(value, ct);
        }
        catch (ApiException e) when (e.Status == HttpStatusCode.NotFound && !_id.HasValue)
        {
            // A racing POST might still commit. Even a re-entered form must use this key.
            EnsureCurrent(ct);
            Missing = true;
        }
    }

    private ValueTask SaveAsync(CancellationToken ct)
    {
        EnsureCurrent(ct);
        return js.InvokeVoidAsync("sessionStorage.setItem", ct, [_slot, _id is null ? _key : $"{_key}|{_id:N}"]);
    }

    private ValueTask RemoveAsync(CancellationToken ct)
    {
        EnsureCurrent(ct);
        return js.InvokeVoidAsync("sessionStorage.removeItem", ct, [_slot]);
    }

    private async Task AcceptAsync(ConnectingPurchaseDto value, CancellationToken ct)
    {
        EnsureCurrent(ct);
        Result = value;
        _id = value.PurchaseId;
        if (!CanRetry)
            _sent = null;
        await SaveAsync(ct);
    }

    public async Task SubmitAsync(CreateConnectingPurchaseRequest request, CancellationToken ct)
    {
        if (Busy || (Started && !CanRetry && !Missing))
            return;
        Busy = true;
        try
        {
            _key ??= Guid.NewGuid().ToString("N");
            _sent ??= request;
            Missing = false;
            await SaveAsync(ct);
            EnsureCurrent(ct);
            ConnectingPurchaseDto value;
            try
            {
                value = await api.PurchaseConnectionAsync(_sent with { PaymentToken = request.PaymentToken }, _key, ct);
            }
            catch (ApiException e) when (e.PurchaseId.HasValue)
            {
                EnsureCurrent(ct);
                _id = e.PurchaseId;
                if (e.Code == ErrorCodes.IdempotencyKeyReuse)
                {
                    Reused = true;
                    _sent = null;
                }
                await SaveAsync(ct);
                await ReadAsync(ct);
                return;
            }
            catch (ApiException e) when (!e.Malformed && PurchaseAttempt.IsDefinite(e) &&
                e.Code is ("invalid_connection" or "trip_changed" or ErrorCodes.TripUnavailable or ErrorCodes.SeatUnavailable
                    or ErrorCodes.ValidationFailed or ErrorCodes.GenderRuleViolation or ErrorCodes.SeatNotFound) &&
                e.Status is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity or HttpStatusCode.Conflict &&
                e.Code != ErrorCodes.IdempotencyKeyReuse && !_id.HasValue)
            {
                await RemoveAsync(ct);
                _sent = null;
                _key = null;
                throw;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or
                ApiException { Status: not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) })
            {
                await ReadAsync(ct);
                return;
            }
            await AcceptAsync(value, ct);
        }
        finally { Busy = false; }
    }
}
