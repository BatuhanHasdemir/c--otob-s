using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

public sealed class CompanyMarkTests
{
    [Theory]
    [InlineData("Anadolu Ekspres", "AE")]
    [InlineData("Ege Yıldızı Turizm", "EY")]
    [InlineData("  Karadeniz   Hatları ", "KH")]
    [InlineData("Metro", "ME")]
    [InlineData("X", "X")]
    [InlineData("", "?")]
    [InlineData("   ", "?")]
    public void Initials_take_the_first_letters_of_the_first_two_words(string name, string expected) =>
        Assert.Equal(expected, CompanyMark.Initials(name));

    [Fact]
    public void Initials_use_Turkish_capitals()
    {
        // A lowercase dotted i becomes İ in Turkish, not I.
        Assert.Equal("İK", CompanyMark.Initials("ilk kervan"));
        Assert.Equal("IŞ", CompanyMark.Initials("ışık"));
    }

    [Theory]
    [InlineData("Anadolu Ekspres")]
    [InlineData("Ege Yıldızı Turizm")]
    [InlineData("Karadeniz Hatları")]
    [InlineData("")]
    public void Hue_is_a_stable_angle(string name)
    {
        var hue = CompanyMark.Hue(name);

        Assert.InRange(hue, 0, 359);
        Assert.Equal(hue, CompanyMark.Hue(name));
    }

    [Fact]
    public void Hue_is_FNV_1a_of_the_name()
    {
        // The 32-bit FNV-1a of "" is the offset basis 0x811C9DC5 (61 mod 360); of "a" it is 0xE40C292C (340 mod 360).
        Assert.Equal(61, CompanyMark.Hue(""));
        Assert.Equal(340, CompanyMark.Hue("a"));
    }

    [Fact]
    public void Different_companies_usually_get_different_hues() =>
        Assert.NotEqual(CompanyMark.Hue("Anadolu Ekspres"), CompanyMark.Hue("Ege Yıldızı Turizm"));

    [Theory]
    [InlineData("")] // hue 61: 61 mod 6 = 1
    [InlineData("a")] // hue 340: 340 mod 6 = 4
    public void Colour_is_the_trip_colour_its_hue_points_to(string name) =>
        Assert.Equal(CompanyMark.TripColours[CompanyMark.Hue(name) % 6], CompanyMark.Colour(name));

    [Fact]
    public void Colour_of_the_examples()
    {
        Assert.Equal("leaf", CompanyMark.Colour(""));
        Assert.Equal("rose", CompanyMark.Colour("a"));
    }

    [Fact]
    public void The_three_demo_companies_get_three_different_colours()
    {
        // The seeded companies (DemoDataSeeder) side by side on the home page and in search results.
        string[] demo = ["Anadolu Ekspres", "Karadeniz Hatları", "Ege Yıldızı Turizm"];

        Assert.Equal(3, demo.Select(CompanyMark.Colour).Distinct().Count());
    }

    [Fact]
    public void Tone_style_names_the_colour_s_token() =>
        Assert.Equal("--tone:var(--hue-rose)", CompanyMark.ToneStyle("a"));
}

public sealed class DaysLaterTests
{
    [Fact]
    public void A_same_day_trip_arrives_zero_days_later() =>
        Assert.Equal(0, Display.DaysLater(Utc(2026, 12, 5, 5, 30), Utc(2026, 12, 5, 11, 0)));

    [Fact]
    public void An_overnight_trip_arrives_one_day_later_in_Turkey_time()
    {
        // 23:00 → 04:30 Turkey time (UTC+3): 20:00Z on 5 December to 01:30Z on 6 December.
        Assert.Equal(1, Display.DaysLater(Utc(2026, 12, 5, 20, 0), Utc(2026, 12, 6, 1, 30)));
    }

    [Fact]
    public void The_day_is_counted_in_Turkey_time_not_UTC()
    {
        // 18:00Z and 22:00Z are the same UTC day, but 22:00Z is 01:00 the next day in Turkey.
        Assert.Equal(1, Display.DaysLater(Utc(2026, 12, 5, 18, 0), Utc(2026, 12, 5, 22, 0)));

        // 21:30Z on the 5th and 02:00Z on the 6th are different UTC days but the same Turkey day (the 6th).
        Assert.Equal(0, Display.DaysLater(Utc(2026, 12, 5, 21, 30), Utc(2026, 12, 6, 2, 0)));
    }

    private static DateTime Utc(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, DateTimeKind.Utc);
}
