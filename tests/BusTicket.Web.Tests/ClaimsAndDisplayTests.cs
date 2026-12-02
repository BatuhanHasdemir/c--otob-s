using BusTicket.Contracts.Auth;
using BusTicket.Contracts.Common;
using BusTicket.Web.Auth;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

public sealed class JwtClaimsTests
{
    [Fact]
    public void Reads_name_role_and_company_from_the_payload()
    {
        var companyId = Guid.Parse("5a0c7e1e-1111-4a3b-9c2d-3e4f5a6b7c8d");
        var token = TestTokens.Jwt(JwtClaims.CompanyAdminRole, "Şule Öztürk", companyId: companyId);

        var principal = JwtClaims.TryRead(token);

        Assert.NotNull(principal);
        Assert.True(principal.Identity!.IsAuthenticated);
        Assert.Equal("Şule Öztürk", principal.Identity.Name);
        Assert.True(principal.IsInRole(JwtClaims.CompanyAdminRole));
        Assert.False(principal.IsInRole(JwtClaims.PassengerRole));
        Assert.Equal(companyId.ToString(), principal.FindFirst(JwtClaims.CompanyId)?.Value);
        Assert.Equal("1796200000", principal.FindFirst("exp")?.Value);
    }

    [Fact]
    public void A_role_array_gives_every_role()
    {
        var token = $"{TestTokens.Encode("{}")}.{TestTokens.Encode("""{"name":"x","role":["Passenger","PlatformAdmin"]}""")}.sig";

        var principal = JwtClaims.TryRead(token)!;

        Assert.True(principal.IsInRole(JwtClaims.PassengerRole));
        Assert.True(principal.IsInRole(JwtClaims.PlatformAdminRole));
    }

    [Theory]
    [InlineData("")]
    [InlineData("only.two")]
    [InlineData("a.%%%.c")]
    [InlineData("a.bm90LWpzb24.c")]
    [InlineData("a.WzEsMl0.c")]
    public void Malformed_tokens_give_no_principal(string token)
    {
        Assert.Null(JwtClaims.TryRead(token));
    }

    [Fact]
    public async Task The_state_provider_follows_the_session()
    {
        var api = new FakeAuthApi();
        var session = Sessions.Create(api, new FakeSessionStorage());
        using var provider = new JwtAuthenticationStateProvider(session);
        var notified = 0;
        provider.AuthenticationStateChanged += _ => notified++;

        Assert.False((await provider.GetAuthenticationStateAsync()).User.Identity!.IsAuthenticated);

        await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);
        var signedIn = (await provider.GetAuthenticationStateAsync()).User;
        Assert.True(signedIn.IsInRole(JwtClaims.PassengerRole));
        Assert.Equal("Zeynep Arslan", signedIn.Identity!.Name);

        await session.LogoutAsync();
        Assert.False((await provider.GetAuthenticationStateAsync()).User.Identity!.IsAuthenticated);
        Assert.Equal(2, notified);
    }
}

public sealed class DisplayTests
{
    private static readonly DateTime DepartureUtc = new(2026, 12, 3, 5, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void Times_are_shown_in_istanbul_time()
    {
        Assert.Equal("08:30", Display.Time(DepartureUtc));
        Assert.Equal("3 Aralık 2026 08:30", Display.DateAndTime(DepartureUtc));
        Assert.Equal("3 Aralık 2026 Perşembe", Display.Day(DepartureUtc));
    }

    [Fact]
    public void A_late_evening_utc_time_is_the_next_day_in_turkey()
    {
        var utc = new DateTime(2026, 12, 2, 22, 0, 0, DateTimeKind.Utc);

        Assert.Equal("3 Aralık 2026 01:00", Display.DateAndTime(utc));
    }

    [Fact]
    public void Today_is_the_istanbul_calendar_day()
    {
        var time = new ManualTimeProvider { Now = new DateTimeOffset(2026, 12, 2, 21, 30, 0, TimeSpan.Zero) };

        Assert.Equal(new DateOnly(2026, 12, 3), Display.TodayInTurkey(time));
    }

    [Theory]
    [InlineData(650, "₺650,00")]
    [InlineData(1300, "₺1.300,00")]
    [InlineData(1234.5, "₺1.234,50")]
    public void Money_uses_turkish_lira_formatting(decimal amount, string expected)
    {
        Assert.Equal(expected, Display.Money(amount));
    }

    [Theory]
    [InlineData(330, "5 sa 30 dk")]
    [InlineData(300, "5 sa")]
    [InlineData(45, "45 dk")]
    public void Durations_are_short(int minutes, string expected)
    {
        Assert.Equal(expected, Display.Duration(DepartureUtc, DepartureUtc.AddMinutes(minutes)));
    }

    [Theory]
    [InlineData("İstanbul", "istanbul")]
    [InlineData("ISTANBUL", "istanbul")]
    [InlineData("Çanakkale", "canakkale")]
    [InlineData("Muğla", "mugla")]
    [InlineData("  Şanlıurfa ", "sanliurfa")]
    public void Search_folding_ignores_case_and_turkish_letters(string text, string expected)
    {
        Assert.Equal(expected, Display.Fold(text));
    }

    [Fact]
    public void Genders_read_in_turkish()
    {
        Assert.Equal("Kadın", Display.Gender(GenderDto.Female));
        Assert.Equal("Erkek", Display.Gender(GenderDto.Male));
    }
}
