using System.ComponentModel.DataAnnotations;
using System.Globalization;
using BusTicket.Application.Contracts.Trips;

namespace BusTicket.UnitTests.Contracts;

/// <summary>
/// Request validation must not depend on the server's culture: on a Turkish machine the decimal
/// separator is ',' and a culture-sensitive Range("0.01", ...) once crashed every trip request (500).
/// The attribute sits on the record's constructor parameter (where ASP.NET Core reads it), so it is
/// taken from there and exercised directly.
/// </summary>
public sealed class ContractValidationTests
{
    public static TheoryData<Type, string> PriceParameters => new()
    {
        { typeof(SaveTripRequest), "tr-TR" },
        { typeof(SaveTripRequest), "en-US" },
        { typeof(SaveTripRequest), "de-DE" },
        { typeof(CreateTripsBulkRequest), "tr-TR" },
        { typeof(CreateTripsBulkRequest), "en-US" },
    };

    [Theory]
    [MemberData(nameof(PriceParameters))]
    public void Price_limits_are_parsed_the_same_in_every_culture(Type requestType, string culture)
    {
        var range = requestType.GetConstructors().Single().GetParameters()
            .Single(p => p.Name == "Price")
            .GetCustomAttributes(typeof(RangeAttribute), inherit: false)
            .Cast<RangeAttribute>()
            .Single();

        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            Assert.True(range.IsValid(750.50m));
            Assert.True(range.IsValid(0.01m));
            Assert.True(range.IsValid(100_000m));
            Assert.False(range.IsValid(0m));
            Assert.False(range.IsValid(100_000.01m));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
