using BusTicket.Domain.Common;
using BusTicket.Domain.Fleet;

namespace BusTicket.UnitTests.Fleet;

public sealed class BusTypeTests
{
    private static readonly Guid CompanyId = Guid.NewGuid();

    [Fact]
    public void Create_copies_the_layout_sorted_by_position()
    {
        var layout = TestLayouts.TwoPlusOne(3);
        layout.Reverse();

        var busType = BusType.Create(CompanyId, "  Travego   2+1 ", layout);

        Assert.Equal(CompanyId, busType.CompanyId);
        Assert.Equal("Travego 2+1", busType.Name);
        Assert.Equal(9, busType.Seats.Count);
        Assert.All(busType.Seats, s => Assert.Equal(busType.Id, s.BusTypeId));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9], busType.Seats.Select(s => s.SeatNumber));
    }

    [Fact]
    public void Update_replaces_name_and_layout()
    {
        var busType = BusType.Create(CompanyId, "Eski", TestLayouts.TwoPlusOne(2));

        busType.Update("Yeni", TestLayouts.TwoPlusTwo(2));

        Assert.Equal("Yeni", busType.Name);
        Assert.Equal(8, busType.Seats.Count);
    }

    [Fact]
    public void Invalid_layout_leaves_the_bus_type_unchanged()
    {
        var busType = BusType.Create(CompanyId, "Eski", TestLayouts.TwoPlusOne(2));

        Assert.Throws<DomainException>(() => busType.Update("Yeni", [new SeatDefinition(1, 1, 1, 1)]));

        Assert.Equal("Eski", busType.Name);
        Assert.Equal(6, busType.Seats.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("   ")]
    public void Invalid_name_is_rejected(string name)
    {
        var exception = Assert.Throws<DomainException>(() => BusType.Create(CompanyId, name, TestLayouts.TwoPlusOne(1)));
        Assert.Equal("invalid_bus_type_name", exception.Code);
    }

    [Fact]
    public void Names_compare_with_turkish_casing() =>
        Assert.Equal(
            BusType.Create(CompanyId, "iç hat", TestLayouts.TwoPlusOne(1)).NormalizedName,
            BusType.Create(CompanyId, "İÇ HAT", TestLayouts.TwoPlusOne(1)).NormalizedName);
}

public sealed class BusTests
{
    private static readonly Guid CompanyId = Guid.NewGuid();
    private static readonly BusType OwnBusType = BusType.Create(CompanyId, "2+1", TestLayouts.TwoPlusOne(2));

    [Fact]
    public void Create_normalizes_the_plate_and_starts_active()
    {
        var bus = Bus.Create(CompanyId, "34 abc 123", OwnBusType);

        Assert.Equal("34ABC123", bus.PlateNumber);
        Assert.Equal(OwnBusType.Id, bus.BusTypeId);
        Assert.True(bus.IsActive);
    }

    [Fact]
    public void Update_changes_plate_type_and_activity()
    {
        var bus = Bus.Create(CompanyId, "34 ABC 123", OwnBusType);
        var other = BusType.Create(CompanyId, "2+2", TestLayouts.TwoPlusTwo(2));

        bus.Update("06 XY 4567", other, isActive: false);

        Assert.Equal("06XY4567", bus.PlateNumber);
        Assert.Equal(other.Id, bus.BusTypeId);
        Assert.False(bus.IsActive);
    }

    [Fact]
    public void Bus_type_of_another_company_is_rejected()
    {
        var foreign = BusType.Create(Guid.NewGuid(), "2+1", TestLayouts.TwoPlusOne(1));

        Assert.Throws<DomainException>(() => Bus.Create(CompanyId, "34 ABC 123", foreign));
    }
}

public sealed class PlateNumbersTests
{
    [Theory]
    [InlineData("34 ABC 123", "34ABC123")]
    [InlineData("34abc123", "34ABC123")]
    [InlineData("06-a-1234", "06A1234")]
    [InlineData("  81 zz 99 ", "81ZZ99")]
    [InlineData("01 A 12345", "01A12345")]
    public void Valid_plates_are_normalized(string input, string expected) =>
        Assert.Equal(expected, PlateNumbers.Normalize(input));

    [Theory]
    [InlineData("")]
    [InlineData("00 ABC 123")]
    [InlineData("82 ABC 123")]
    [InlineData("34 ABCD 12")]
    [InlineData("34 ABC 1")]
    [InlineData("ABC 123")]
    [InlineData("34 ÇÖ 123")]
    [InlineData("34 ABC 123456")]
    public void Invalid_plates_are_rejected(string input)
    {
        var exception = Assert.Throws<DomainException>(() => PlateNumbers.Normalize(input));
        Assert.Equal(PlateNumbers.ErrorCode, exception.Code);
    }

    [Theory]
    [InlineData("34ABC123", "34 ABC 123")]
    [InlineData("06A1234", "06 A 1234")]
    public void Normalized_plates_are_formatted_for_display(string normalized, string expected) =>
        Assert.Equal(expected, PlateNumbers.Format(normalized));
}
