using System.Net;
using BusTicket.Application.Contracts.Trips;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

public sealed class CitiesTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task All_81_provinces_are_listed_anonymously_in_turkish_order()
    {
        var response = await factory.CreateClient().GetAsync("/api/cities", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cities = await ReadAsync<List<CityDto>>(response);
        Assert.Equal(81, cities.Count);
        Assert.Equal(Enumerable.Range(1, 81), cities.Select(c => c.PlateCode).Order());
        Assert.Contains(new CityDto(34, "İstanbul", 34), cities);
        Assert.Contains(new CityDto(81, "Düzce", 81), cities);

        // Turkish alphabet: Bursa < Çanakkale < Çankırı < Çorum < Denizli; İzmir after Isparta and Iğdır.
        var names = cities.Select(c => c.Name).ToList();
        Assert.True(names.IndexOf("Bursa") < names.IndexOf("Çanakkale"));
        Assert.True(names.IndexOf("Çorum") < names.IndexOf("Denizli"));
        Assert.True(names.IndexOf("Isparta") < names.IndexOf("İstanbul"));
        Assert.Equal("Adana", names[0]);
        Assert.Equal("Zonguldak", names[^1]);
    }
}
