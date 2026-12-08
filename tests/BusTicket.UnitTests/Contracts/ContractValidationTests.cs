using System.ComponentModel.DataAnnotations;
using System.Globalization;
using BusTicket.Contracts.Trips;

namespace BusTicket.UnitTests.Contracts;

/// <summary>
/// Request validation must not depend on the server's culture: on a Turkish machine the decimal
/// separator is ',' and a culture-sensitive Range("0.01", ...) once crashed every trip request (500).
/// The attribute sits on the record's constructor parameter (where ASP.NET Core reads it), so it is
/// taken from there and exercised directly.
/// </summary>
public sealed class ContractValidationTests
{
    public static TheoryData<Type, string, string> PriceParameters => new()
    {
        { typeof(SaveTripRequest), "Price", "tr-TR" },
        { typeof(SaveTripRequest), "Price", "en-US" },
        { typeof(SaveTripRequest), "Price", "de-DE" },
        { typeof(SaveTripRequest), "ListPrice", "tr-TR" },
        { typeof(SaveTripRequest), "ListPrice", "en-US" },
        { typeof(CreateTripsBulkRequest), "Price", "tr-TR" },
        { typeof(CreateTripsBulkRequest), "Price", "en-US" },
        { typeof(CreateTripsBulkRequest), "ListPrice", "tr-TR" },
    };

    [Theory]
    [MemberData(nameof(PriceParameters))]
    public void Price_limits_are_parsed_the_same_in_every_culture(Type requestType, string parameter, string culture)
    {
        var range = requestType.GetConstructors().Single().GetParameters()
            .Single(p => p.Name == parameter)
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

    [Theory]
    [InlineData(null, true)]
    [InlineData("650.01", true)]
    [InlineData("650", false)]
    [InlineData("500", false)]
    public void An_undiscounted_price_must_be_above_the_price(string? listPrice, bool valid)
    {
        var list = listPrice is null ? (decimal?)null : decimal.Parse(listPrice, CultureInfo.InvariantCulture);
        var single = new SaveTripRequest(34, 6, Guid.NewGuid(), new DateOnly(2027, 1, 4), "09:30", 330, 650m, list);
        var bulk = new CreateTripsBulkRequest(
            34, 6, Guid.NewGuid(), "09:30", 330, [DayOfWeek.Monday], new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 10), 650m, list);

        foreach (var request in new object[] { single, bulk })
        {
            var results = new List<ValidationResult>();
            var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

            Assert.Equal(valid, isValid);
            if (!valid)
            {
                Assert.Equal(["ListPrice"], results.Single().MemberNames);
            }
        }
    }
}
