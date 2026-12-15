using System.Net;
using System.Reflection;
using System.Text;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Api;
using BusTicket.Web.Auth;
using Microsoft.Extensions.Configuration;

namespace BusTicket.Web.Tests;

public sealed class ErrorMessagesTests
{
    /// <summary>Every code the API sends: the shared ones and the connecting search's own (phase 20 shows it).</summary>
    private static IEnumerable<string> AllErrorCodes() =>
        new[] { typeof(ErrorCodes), typeof(ConnectingTripErrors) }
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!);

    private static ApiException Api(HttpStatusCode status, string? code, params int[] seats) =>
        new(status, code, null, seats, [], new Dictionary<string, string[]>());

    private static ApiException WithDates(string code, IEnumerable<DateOnly> dates) =>
        new(HttpStatusCode.Conflict, code, null, [], dates.ToList(), new Dictionary<string, string[]>());

    [Fact]
    public void Every_api_error_code_has_a_turkish_message()
    {
        var missing = AllErrorCodes().Where(code => !ErrorMessages.Has(code)).ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void No_message_is_mapped_to_a_code_the_api_does_not_send()
    {
        var unknown = ErrorMessages.MappedCodes.Except(AllErrorCodes()).ToList();

        Assert.Empty(unknown);
    }

    [Fact]
    public void Known_codes_win_over_the_status_and_seats_are_listed()
    {
        var message = ErrorMessages.For(Api(HttpStatusCode.Conflict, ErrorCodes.SeatUnavailable, 3, 5));

        Assert.Equal("Seçtiğiniz koltuk artık müsait değil. Lütfen başka bir koltuk seçin. (Koltuk: 3, 5)", message);
    }

    [Fact]
    public void Conflicting_days_of_a_bulk_schedule_are_listed()
    {
        var message = ErrorMessages.For(WithDates(ErrorCodes.BusScheduleConflict, [new(2026, 12, 23), new(2026, 12, 25)]));

        Assert.Equal("Otobüsün bu saatlerde başka bir seferi var. (Tarih: 23.12.2026, 25.12.2026)", message);
    }

    [Fact]
    public void A_long_list_of_days_is_shortened()
    {
        var days = Enumerable.Range(0, ErrorMessages.MaxListedDates + 3).Select(i => new DateOnly(2027, 1, 1).AddDays(i));

        var message = ErrorMessages.For(WithDates(ErrorCodes.BusScheduleConflict, days));

        Assert.EndsWith("01.01.2027, 02.01.2027, 03.01.2027, 04.01.2027, 05.01.2027, 06.01.2027, 07.01.2027, 08.01.2027, 09.01.2027, 10.01.2027 ve 3 gün daha)", message);
    }

    [Theory]
    [InlineData(HttpStatusCode.PaymentRequired, "Ödeme alınamadı.")]
    [InlineData(HttpStatusCode.NotFound, "Aradığınız kayıt bulunamadı.")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyin.")]
    public void Unknown_codes_fall_back_to_the_status(HttpStatusCode status, string expected)
    {
        Assert.Equal(expected, ErrorMessages.For(Api(status, "some_future_code")));
    }

    [Fact]
    public void Transport_failures_have_their_own_messages()
    {
        Assert.StartsWith("Sunucuya ulaşılamıyor", ErrorMessages.ForException(new HttpRequestException()));
        Assert.StartsWith("İstek zaman aşımına uğradı", ErrorMessages.ForException(new TaskCanceledException()));
    }
}

public sealed class ApiExceptionTests
{
    private static HttpResponseMessage Response(HttpStatusCode status, string body, string mediaType = "application/problem+json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    [Fact]
    public async Task Reads_code_detail_and_seats_from_problem_details()
    {
        using var response = Response(
            HttpStatusCode.UnprocessableEntity,
            """{"status":422,"detail":"Seat 9 breaks the rule.","code":"gender_rule_violation","seatNumbers":[9]}""");

        var exception = await ApiException.FromResponseAsync(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, exception.Status);
        Assert.Equal(ErrorCodes.GenderRuleViolation, exception.Code);
        Assert.Equal([9], exception.SeatNumbers);
        Assert.Equal("Seat 9 breaks the rule.", exception.Message);
    }

    [Theory]
    [InlineData("bus_schedule_conflict", "conflictingDates")]
    [InlineData("departure_in_past", "pastDates")]
    public async Task Reads_the_days_named_by_schedule_errors_in_order(string code, string extension)
    {
        using var response = Response(
            HttpStatusCode.Conflict,
            $$"""{"status":409,"code":"{{code}}","{{extension}}":["2026-12-25","2026-12-23","not-a-date",7]}""");

        var exception = await ApiException.FromResponseAsync(response);

        Assert.Equal([new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 25)], exception.Dates);
    }

    [Fact]
    public async Task Reads_validation_errors()
    {
        using var response = Response(
            HttpStatusCode.BadRequest,
            """{"status":400,"code":"validation_failed","errors":{"Passengers[0].FullName":["Too short."]}}""");

        var exception = await ApiException.FromResponseAsync(response);

        Assert.Equal(["Too short."], exception.FieldErrors["passengers[0].fullname"]);
    }

    [Fact]
    public async Task A_body_that_is_not_json_leaves_only_the_status()
    {
        using var response = Response(HttpStatusCode.BadGateway, "<html>proxy error</html>", "text/html");

        var exception = await ApiException.FromResponseAsync(response);

        Assert.Equal(HttpStatusCode.BadGateway, exception.Status);
        Assert.Null(exception.Code);
        Assert.Empty(exception.SeatNumbers);
        Assert.Empty(exception.Dates);
    }
}

public sealed class ApiAddressTests
{
    private static IConfiguration Config(string? baseUrl, string? httpBaseUrl = null) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Api:BaseUrl"] = baseUrl,
            ["Api:HttpBaseUrl"] = httpBaseUrl,
        }).Build();

    [Theory]
    [InlineData("https://localhost:7090/", "https://localhost:7080/")]
    [InlineData("http://localhost:5090/", "http://localhost:5080/")]
    public void The_page_scheme_picks_the_api_address(string page, string expected)
    {
        var address = ApiAddress.Resolve(Config("https://localhost:7080/", "http://localhost:5080/"), page);

        Assert.Equal(new Uri(expected), address);
    }

    [Fact]
    public void Without_an_http_address_the_main_one_is_used_and_gets_a_trailing_slash()
    {
        var address = ApiAddress.Resolve(Config("https://api.example.com/busticket"), "http://localhost:5090/");

        Assert.Equal("https://api.example.com/busticket/", address.AbsoluteUri);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("ftp://api.example.com/")]
    public void A_missing_or_invalid_address_fails_fast(string? baseUrl)
    {
        Assert.Throws<InvalidOperationException>(() => ApiAddress.Resolve(Config(baseUrl), "https://localhost:7090/"));
    }
}

public sealed class ReturnUrlTests
{
    [Theory]
    [InlineData("/", true)]
    [InlineData("/biletlerim", true)]
    [InlineData("/sefer/01a236ff-e1ec-757d-a73f-306ae881322f?x=1", true)]
    [InlineData("//evil.example/", false)]
    [InlineData("/\\evil.example/", false)]
    [InlineData("https://evil.example/", false)]
    [InlineData("biletlerim", false)]
    [InlineData("/bilet\nlerim", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_local_paths_are_accepted(string? url, bool expected)
    {
        Assert.Equal(expected, ReturnUrl.IsLocal(url));
        Assert.Equal(expected ? url : "/", ReturnUrl.Sanitize(url));
    }
}
