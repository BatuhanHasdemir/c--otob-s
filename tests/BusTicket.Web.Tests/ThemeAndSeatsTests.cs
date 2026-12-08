using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

public class ThemeModesTests
{
    [Theory]
    [InlineData("dark", ThemeMode.Dark)]
    [InlineData("light", ThemeMode.Light)]
    [InlineData(null, ThemeMode.Light)]
    [InlineData("", ThemeMode.Light)]
    [InlineData("Dark", ThemeMode.Light)]
    [InlineData("blue", ThemeMode.Light)]
    public void Anything_but_dark_is_light(string? stored, ThemeMode expected) =>
        Assert.Equal(expected, ThemeModes.Parse(stored));

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void Stored_value_reads_back_as_the_same_mode(ThemeMode mode) =>
        Assert.Equal(mode, ThemeModes.Parse(ThemeModes.ToStored(mode)));

    [Fact]
    public void Switch_offers_the_other_theme()
    {
        Assert.Equal(ThemeMode.Dark, ThemeModes.Other(ThemeMode.Light));
        Assert.Equal(ThemeMode.Light, ThemeModes.Other(ThemeMode.Dark));
        Assert.Equal("Karanlık temaya geç", ThemeModes.SwitchLabel(ThemeMode.Light));
        Assert.Equal("Aydınlık temaya geç", ThemeModes.SwitchLabel(ThemeMode.Dark));
    }
}

public class SeatsLeftTests
{
    [Theory]
    [InlineData(0, 40, "Boş koltuk yok")]
    [InlineData(10, 40, "Son 10 koltuk")]
    [InlineData(1, 40, "Son 1 koltuk")]
    [InlineData(11, 40, "11 boş koltuk")]
    [InlineData(40, 40, "40 boş koltuk")]
    public void Text_names_the_free_seats_and_warns_when_few_are_left(int available, int total, string expected) =>
        Assert.Equal(expected, Display.SeatsLeft(available, total));

    [Theory]
    [InlineData(0, 40, false)]
    [InlineData(10, 40, true)]
    [InlineData(11, 40, false)]
    public void A_quarter_or_less_is_few(int available, int total, bool expected) =>
        Assert.Equal(expected, Display.FewSeatsLeft(available, total));
}
