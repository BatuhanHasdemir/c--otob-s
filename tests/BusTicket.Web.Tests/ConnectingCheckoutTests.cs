using System.Net;
using System.Text.Json;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Api;
using BusTicket.Web.Auth;
using BusTicket.Web.Purchase;
using BusTicket.Web.Tickets;
using Microsoft.JSInterop;

namespace BusTicket.Web.Tests;

public sealed class ConnectingCheckoutTests
{
    private static readonly DateTime Start = new ManualTimeProvider().GetUtcNow().UtcDateTime.AddDays(2);
    private static readonly Guid Owner = new("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Id = new("20000000-0000-0000-0000-000000000002");
    private static readonly Guid First = new("30000000-0000-0000-0000-000000000003");
    private static readonly Guid Second = new("40000000-0000-0000-0000-000000000004");
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Captured_session_callback_after_component_disposal_does_not_interrupt_logout()
    {
        var auth = new FakeAuthApi();
        var session = Sessions.Create(auth, new FakeSessionStorage());
        await session.AcceptAsync(auth.Issue());
        using var page = new Pages.ConnectingCheckout();
        var type = page.GetType();
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        type.GetProperty("Session", flags)!.SetValue(page, session);
        type.GetField("_owner", flags)!.SetValue(page, session.Current!.User.Id);
        using var scope = new CancellationTokenSource();
        var token = scope.Token;
        type.GetField("_scope", flags)!.SetValue(page, scope);
        session.Changed += page.Dispose;
        type.GetMethod("OnInitialized", flags)!.Invoke(page, null);
        await session.LogoutAsync();
        Assert.True(token.IsCancellationRequested);
        Assert.Single(auth.LogoutCalls);
        await session.AcceptAsync(auth.Issue());
        await session.LogoutAsync();
        Assert.Equal(2, auth.LogoutCalls.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>proxy</html>")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"code":"seat_unavailable","seatNumbers":[1.5,2147483648]}""")]
    [InlineData("""{"code":"trip_changed","purchaseId":{},"legIndex":"two","errors":{"test":[7]}}""")]
    public async Task Uncertain_conflict_keeps_key_and_checks_status(string body)
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.Conflict, body),
            _ => Reply("Confirmed"));
        var attempt = Attempt(handler, new Tab());
        await attempt.SubmitAsync(Filled().Request("test"), Ct);
        Assert.True(JourneyDisplay.Confirmed(attempt.Result!));
        Assert.Equal(HttpMethod.Get, handler.Sent[1].Method);
        Assert.Equal(handler.Sent[0].IdempotencyKey, handler.Sent[1].IdempotencyKey);
    }

    [Fact]
    public async Task Mixed_problem_fields_keep_valid_values()
    {
        using var response = RecordingHandler.Json(HttpStatusCode.Conflict,
            """{"code":"seat_unavailable","purchaseId":"20000000-0000-0000-0000-000000000002","legIndex":2,"errors":{"a":[7,"geçerli"],"b":true},"seatNumbers":[3,0,-1,1.5,2147483648,null,4]}""");
        var error = await ApiException.FromResponseAsync(response);
        Assert.Equal(Id, error.PurchaseId);
        Assert.Equal(2, error.LegIndex);
        Assert.Equal("seat_unavailable", error.Code);
        Assert.Equal([3, 4], error.SeatNumbers);
        Assert.Equal("geçerli", Assert.Single(error.FieldErrors["a"]));
        Assert.DoesNotContain("b", error.FieldErrors.Keys);
    }

    private static SeatMapDto Map(bool second = false)
    {
        var start = second ? Start.AddHours(3) : Start;
        var trip = new TripSummaryDto(second ? Second : First, second ? "B" : "A",
            second ? 6 : 35, second ? "Ankara" : "İzmir", second ? 61 : 6, second ? "Trabzon" : "Ankara",
            start, start.AddHours(2), second ? 500 : 300, null, 6, 7);
        return new(trip, Enumerable.Range(1, 7).Select(n => new SeatMapSeatDto(n, n, 1, null,
            n == 7 ? SeatAvailability.Unavailable : SeatAvailability.Available, null, n == 6 ? GenderDto.Female : null)).ToList());
    }

    private static JourneyForm Filled()
    {
        var form = new JourneyForm(Map(), Map(true));
        form.Rows[0].Name = "Ada Test";
        form.Rows[0].Gender = GenderDto.Male;
        form.Select(0, 0, 5);
        form.Select(0, 1, 1);
        return form;
    }

    [Fact]
    public void Crossed_seats_keep_identity_through_sort_replace_and_resize()
    {
        var form = Filled();
        form.Resize(5);
        for (var i = 1; i < 5; i++)
        {
            form.Rows[i].Name = $"Test {i}";
            form.Rows[i].Gender = GenderDto.Female;
            Assert.Null(form.Select(i, 0, 5 - i));
            Assert.Null(form.Select(i, 1, i + 1));
        }
        Assert.Equal(4000m, form.Total);
        Assert.NotNull(form.Select(1, 0, 5));
        Assert.Null(form.Select(1, 1, 6));
        Assert.Equal(new ConnectingPassengerRequest("Test 1", GenderDto.Female, 4, 6), form.Request("test").Passengers[1]);
        Assert.Equal(1, form.Maps[0].Passengers[0].SeatNumber);
        form.Resize(1);
        Assert.Equal(5, Assert.Single(form.Maps[0].Passengers).SeatNumber);
        Assert.Equal(1, Assert.Single(form.Maps[1].Passengers).SeatNumber);
        Assert.Throws<ArgumentOutOfRangeException>(() => form.Resize(6));
        Assert.Throws<ArgumentOutOfRangeException>(() => form.Resize(0));
    }

    [Fact]
    public void Invalid_passenger_and_map_focus_and_gender_restrictions()
    {
        var form = Filled();
        form.Resize(2);
        Assert.Equal(1, form.Validate()!.Passenger);
        form.Rows[1].Name = "Ada İki";
        Assert.Contains("Cinsiyet", form.Validate()!.Message);
        form.Rows[1].Gender = GenderDto.Male;
        Assert.Equal(0, form.Validate()!.Map);
        Assert.NotNull(form.Select(1, 0, 7));
        Assert.NotNull(form.Select(1, 0, 6));
        form.Rows[1].Gender = GenderDto.Female;
        Assert.Null(form.Select(1, 0, 6));
        Assert.Equal(1, form.Validate()!.Map);
        Assert.Null(form.Select(1, 1, 6));
        Assert.Null(form.Validate());
        form.Rows[1].Gender = GenderDto.Male;
        Assert.Throws<InvalidOperationException>(() => form.Request("test"));
    }

    [Fact]
    public void Refresh_drops_only_the_lost_seat_and_uses_new_quote()
    {
        var form = Filled();
        var map = Map(true);
        form.Reload(1, map with
        {
            Trip = map.Trip with { Price = 501, ArrivalUtc = map.Trip.ArrivalUtc.AddMinutes(1) },
            Seats = map.Seats.Skip(1).ToList(),
        });
        Assert.Equal(1, form.Validate()!.Map);
        Assert.Equal(5, form.Rows[0].Seats[0]);
        form.Select(0, 1, 2);
        Assert.Equal(801, form.Total);
        Assert.Equal(501, form.Request("test").SecondLeg.UnitPrice);
        Assert.Equal("Ada Test", form.Request("test").Passengers[0].FullName);
    }

    private static ConnectingPurchaseDto Purchase(string state)
    {
        var request = Filled().Request("test");
        ConnectingPurchaseLegDto Leg(int n, ReviewedLeg trip)
        {
            var ticket = new TicketDto(trip.TripId, n == 1 ? 5 : 1, "Ada Test", GenderDto.Male,
                trip.UnitPrice, TicketStatusDto.Active, null, null);
            var booking = new BookingDto(trip.TripId, $"ABC00{n}", BookingStatusDto.Confirmed, trip.UnitPrice,
                Start, Start, new(trip.TripId, $"Firma {n}", "A", "B", trip.DepartureUtc, trip.ArrivalUtc,
                TripStatusDto.Scheduled), [ticket]);
            return new(n, booking.BookingId, trip.TripId, booking.Trip.CompanyName, trip, state == "Confirmed" ? booking : null);
        }
        return new(Id, Start, Start.AddMinutes(10), state, null, 800,
            state == "Pending" ? "Unrecorded" : "Succeeded", "None", [Leg(1, request.FirstLeg), Leg(2, request.SecondLeg)]);
    }

    private static HttpResponseMessage Reply(string state, HttpStatusCode status = HttpStatusCode.OK) =>
        RecordingHandler.Json(status, JsonSerializer.Serialize(Purchase(state), ApiJson.Options));

    private static BusTicketApi Client(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") });

    private static JourneyAttempt Attempt(HttpMessageHandler handler, Tab tab) =>
        new(Client(handler), tab, Owner, First, Second, static () => true);

    private sealed class Tab : IJSRuntime
    {
        public Dictionary<string, string> Values { get; } = [];
        public TaskCompletionSource? Gate { get; init; }

        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) =>
            InvokeAsync<T>(identifier, CancellationToken.None, args);

        public async ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            var slot = (string)args![0]!;
            switch (identifier)
            {
                case "sessionStorage.getItem": return (T)(object)Values.GetValueOrDefault(slot)!;
                case "sessionStorage.removeItem": Values.Remove(slot); break;
                case "sessionStorage.setItem":
                    Values[slot] = (string)args[1]!;
                    if (Gate is not null) await Gate.Task.WaitAsync(cancellationToken);
                    break;
                default: throw new InvalidOperationException();
            }
            return default!;
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Explicit_logout_attempts_each_cleanup_once_before_revocation(bool storageFails, bool tokenFails)
    {
        var response = new FakeAuthApi().Issue();
        var handler = new RecordingHandler(_ => RecordingHandler.Status(HttpStatusCode.NoContent));
        var auth = new AuthApi(new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") });
        var cleared = new List<Guid>();
        var storage = new FakeSessionStorage
        {
            OnClearConnectingAttempts = id =>
            {
                Assert.Empty(handler.Sent);
                cleared.Add(id);
                if (storageFails) throw new JSException("sessionStorage unavailable");
            },
        };
        var session = new SessionManager(auth, storage, new ManualTimeProvider(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<SessionManager>.Instance);
        await session.AcceptAsync(response);
        if (tokenFails) storage.BeforeWrite = _ => throw new JSException("removeItem failed");
        await session.LogoutAsync();
        await session.LogoutAsync();

        Assert.Null(session.Current);
        Assert.Equal(tokenFails ? response.RefreshToken : null, storage.RefreshToken);
        Assert.Equal(response.User.Id, Assert.Single(cleared));
        var request = Assert.Single(handler.Sent);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/api/auth/logout", request.Uri!.AbsolutePath);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal(response.RefreshToken, body.RootElement.GetProperty("refreshToken").GetString());
    }

    private sealed class DelayedResponse : HttpMessageHandler
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<HttpResponseMessage> Response { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Started.SetResult();
            return Response.Task;
        }
    }

    [Theory]
    [InlineData(200)]
    [InlineData(402)]
    [InlineData(409)]
    public async Task Late_post_cannot_restore_or_remove_an_attempt_after_logout(int status)
    {
        var auth = new FakeAuthApi();
        var tab = new Tab();
        var session = Sessions.Create(auth, new FakeSessionStorage
        {
            OnClearConnectingAttempts = id => tab.Values.Remove($"connection:{id:N}:{First:N}:{Second:N}"),
        });
        var a = auth.Issue();
        await session.AcceptAsync(a);
        var delayed = new DelayedResponse();
        var old = new JourneyAttempt(Client(new AuthMessageHandler(session) { InnerHandler = delayed }),
            tab, a.User.Id, First, Second, () => session.Current?.User.Id == a.User.Id);
        // Deliberately leave the request token live to exercise the independent owner check.
        var pending = old.SubmitAsync(Filled().Request("test"), Ct);
        await delayed.Started.Task.WaitAsync(Ct);
        var previous = Assert.Single(tab.Values).Value;
        await session.LogoutAsync();
        Assert.Empty(tab.Values);

        var b = auth.Issue();
        await session.AcceptAsync(b with { User = b.User with { Id = Owner } });
        var handler = new RecordingHandler(_ => Reply("Pending", HttpStatusCode.Accepted));
        var current = new JourneyAttempt(Client(new AuthMessageHandler(session) { InnerHandler = handler }),
            tab, Owner, First, Second, () => session.Current?.User.Id == Owner);
        await current.SubmitAsync(Filled().Request("test"), Ct);
        var saved = Assert.Single(tab.Values);
        Assert.Equal($"connection:{Owner:N}:{First:N}:{Second:N}", saved.Key);
        Assert.NotEqual(previous, Assert.Single(handler.Sent).IdempotencyKey);
        Assert.Equal($"{handler.Sent[0].IdempotencyKey}|{Id:N}", saved.Value);

        delayed.Response.SetResult(status switch
        {
            200 => Reply("Confirmed"),
            402 => RecordingHandler.Json(HttpStatusCode.PaymentRequired, JsonSerializer.Serialize(new { purchaseId = Id })),
            _ => RecordingHandler.Json(HttpStatusCode.Conflict, """{"code":"trip_changed"}"""),
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Null(old.Result);
        Assert.Equal("Pending", current.Result!.State);
        Assert.Equal(saved, Assert.Single(tab.Values));
    }

    [Fact]
    public async Task Double_click_sends_once_and_accepts_only_two_confirmed_PNRs()
    {
        var handler = new RecordingHandler(_ => Reply("Confirmed", HttpStatusCode.Created));
        var tab = new Tab { Gate = new() };
        var attempt = Attempt(handler, tab);
        var request = Filled().Request("tok_success");
        var first = attempt.SubmitAsync(request, Ct);
        await attempt.SubmitAsync(request, Ct);
        Assert.True(attempt.Busy);
        tab.Gate.SetResult();
        await first;
        Assert.Equal("/api/connecting-purchases", Assert.Single(handler.Sent).Uri!.AbsolutePath);
        var result = attempt.Result!;
        Assert.True(JourneyDisplay.Confirmed(result));
        Assert.False(JourneyDisplay.Confirmed(result with { Legs = [result.Legs[0]] }));
        Assert.False(JourneyDisplay.Confirmed(result with { Legs = [result.Legs[0], result.Legs[0]] }));
        Assert.Matches("^[a-f0-9]{32}[|][a-f0-9]{32}$", Assert.Single(tab.Values).Value);
    }

    [Fact]
    public async Task Lost_response_recovers_by_key_and_pending_retry_keeps_original_intention()
    {
        var handler = new RecordingHandler(_ => throw new HttpRequestException(), _ => Reply("Pending"),
            _ => Reply("Pending", HttpStatusCode.Accepted), _ => Reply("Confirmed"));
        var attempt = Attempt(handler, new Tab());
        var request = Filled().Request("tok_gateway_error");
        await attempt.SubmitAsync(request, Ct);
        Assert.Equal(HttpMethod.Get, handler.Sent[1].Method);
        Assert.Equal("/api/connecting-purchases/by-key", handler.Sent[1].Uri!.AbsolutePath);
        Assert.Null(handler.Sent[1].Body);
        Assert.True(attempt.CanRetry);
        await attempt.SubmitAsync(request with { PaymentToken = "tok_success" }, Ct);
        Assert.Single(handler.Sent.Select(s => s.IdempotencyKey).Distinct());
        Assert.Contains("tok_success", handler.Sent[2].Body);
        await attempt.LookupAsync(Ct);
        Assert.Equal(HttpMethod.Get, handler.Sent[3].Method);
        Assert.True(JourneyDisplay.Confirmed(attempt.Result!));
    }

    [Fact]
    public async Task Refresh_after_401_uses_only_the_owners_key_and_then_id()
    {
        var auth = new FakeAuthApi { OnRefresh = _ => Task.FromResult<BusTicket.Contracts.Auth.AuthResponse?>(null) };
        var cleared = new List<Guid>();
        var session = Sessions.Create(auth, new FakeSessionStorage { OnClearConnectingAttempts = cleared.Add });
        await session.AcceptAsync(auth.Issue());
        var owner = session.Current!.User.Id;
        var handler = new RecordingHandler(_ => RecordingHandler.Status(HttpStatusCode.Unauthorized),
            _ => Reply("Pending"), _ => Reply("Confirmed"));
        var api = Client(new AuthMessageHandler(session) { InnerHandler = handler });
        var tab = new Tab();
        bool Active() => session.Current?.User.Id == owner;
        var attempt = new JourneyAttempt(api, tab, owner, First, Second, Active);
        await Assert.ThrowsAsync<ApiException>(() => attempt.SubmitAsync(Filled().Request("test"), Ct));
        Assert.Null(session.Current);
        Assert.Empty(cleared);
        Assert.Equal(handler.Sent[0].IdempotencyKey, Assert.Single(tab.Values).Value);
        await new JourneyAttempt(api, tab, Owner, First, Second, () => session.Current?.User.Id == Owner).RestoreAsync(Ct);
        await new JourneyAttempt(api, tab, owner, Second, First, Active).RestoreAsync(Ct);
        Assert.Single(handler.Sent);
        await session.AcceptAsync(auth.Issue());
        var restored = new JourneyAttempt(api, tab, owner, First, Second, Active);
        await restored.RestoreAsync(Ct);
        Assert.Equal("Pending", restored.Result!.State);
        Assert.Equal(handler.Sent[0].IdempotencyKey, handler.Sent[1].IdempotencyKey);
        await new JourneyAttempt(api, tab, owner, First, Second, Active).RestoreAsync(Ct);
        Assert.EndsWith($"/{Id}", handler.Sent[2].Uri!.AbsolutePath);
        Assert.All(handler.Sent.Skip(1), r => Assert.Equal(HttpMethod.Get, r.Method));
        Assert.Empty(cleared);
        Assert.Empty(auth.LogoutCalls);
    }

    [Theory]
    [InlineData(402, "Declined", "reddedildi")]
    [InlineData(409, "Expired", "Süre doldu")]
    [InlineData(409, "Compensated", "iade edildi")]
    [InlineData(502, "CompensationFailed", "Destek")]
    [InlineData(422, "Pending", "bekleniyor")]
    public async Task Recorded_failure_is_read_before_any_new_purchase(int status, string state, string text)
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json((HttpStatusCode)status,
            JsonSerializer.Serialize(new { purchaseId = Id, code = status == 422 ? ErrorCodes.IdempotencyKeyReuse : "failure" })),
            _ => Reply(state));
        var attempt = Attempt(handler, new Tab());
        await attempt.SubmitAsync(Filled().Request("test"), Ct);
        Assert.Equal(HttpMethod.Get, handler.Sent[1].Method);
        Assert.Contains(text, JourneyDisplay.Status(attempt.Result!));
        Assert.False(attempt.CanRetry);
        Assert.Equal(state is "Declined" or "Expired" or "Compensated", attempt.CanRestart);
    }

    [Fact]
    public async Task Quote_change_returns_leg_for_new_review()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.Conflict,
            """{"code":"trip_changed","legIndex":2}"""));
        var tab = new Tab();
        var attempt = Attempt(handler, tab);
        var error = await Assert.ThrowsAsync<ApiException>(() => attempt.SubmitAsync(Filled().Request("test"), Ct));
        Assert.Equal(2, error.LegIndex);
        Assert.False(attempt.Started);
        Assert.Empty(tab.Values);
        Assert.Single(handler.Sent);
    }

    [Theory]
    [InlineData(RefundStatusDto.Pending, "İade işleniyor")]
    [InlineData(RefundStatusDto.Succeeded, "İade edildi")]
    [InlineData(RefundStatusDto.Failed, "İade yapılamadı")]
    public void Cancellation_preserves_other_PNR_and_active_PDF(RefundStatusDto status, string message)
    {
        var purchase = Purchase("Confirmed");
        var first = purchase.Legs[0].Booking!.Tickets.Single();
        var other = purchase.Legs[1].Booking!.Tickets.Single();
        var prompt = JourneyDisplay.Remaining(purchase, first);
        Assert.Contains("ABC001", prompt);
        Assert.Contains("ABC002", prompt);
        Assert.Contains("koltuk 1", prompt);
        var cancelled = first with { Status = TicketStatusDto.CancelledByPassenger,
            Refund = new(270, 90, RefundReasonDto.PassengerCancellation, status) };
        Assert.False(TicketActions.CanDownload(cancelled));
        Assert.True(TicketActions.CanDownload(other));
        Assert.Contains(message, TicketActions.RefundText(cancelled));
        Assert.Contains("işleniyor", JourneyDisplay.Status(Purchase("CompensationPending")));
    }

    [Fact]
    public async Task Direct_list_PNR_and_PDF_routes_remain_independent()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, "[]"),
            _ => RecordingHandler.Json(HttpStatusCode.OK, "[]"),
            _ => RecordingHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(Purchase("Confirmed").Legs[0].Booking, ApiJson.Options)),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1]) });
        var api = Client(handler);
        await api.GetMyBookingsAsync(Ct);
        await api.GetConnectingPurchasesAsync(Ct);
        var booking = await api.GetBookingAsync("ABC001", Ct);
        await api.GetTicketPdfAsync(booking.Tickets.Single().TicketId, Ct);
        Assert.Equal(new[] { "/api/bookings", "/api/connecting-purchases", "/api/bookings/ABC001", $"/api/tickets/{First}/pdf" },
            handler.Sent.Select(s => s.Uri!.AbsolutePath));
    }
}
