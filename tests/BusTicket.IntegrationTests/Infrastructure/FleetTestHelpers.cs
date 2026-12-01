using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Auth;
using BusTicket.Application.Contracts.Auth;
using BusTicket.Application.Contracts.Fleet;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;

namespace BusTicket.IntegrationTests.Infrastructure;

public sealed record CompanyAdminSession(HttpClient Client, TestUser User, Guid CompanyId, AuthResponse Auth);

public static class FleetTestHelpers
{
    public static async Task<HttpClient> PlatformAdminClientAsync(BusTicketApiFactory factory)
    {
        var auth = await LoginAsync(
            factory.CreateClient(), BusTicketApiFactory.PlatformAdminEmail, BusTicketApiFactory.PlatformAdminPassword);
        return factory.CreateAuthenticatedClient(auth.AccessToken);
    }

    /// <summary>A signed-in admin of a fresh company (or of the given one).</summary>
    public static async Task<CompanyAdminSession> CompanyAdminAsync(BusTicketApiFactory factory, Guid? companyId = null)
    {
        var user = await CreateUserAsync(factory, Roles.CompanyAdmin, companyId);
        var auth = await LoginAsync(factory.CreateClient(), user.Email, user.Password);
        return new CompanyAdminSession(factory.CreateAuthenticatedClient(auth.AccessToken), user, user.CompanyId!.Value, auth);
    }

    /// <summary>2+1: single seat in column 1, aisle in column 2, pair in columns 3–4.</summary>
    public static List<SeatDto> TwoPlusOne(int rows) =>
        Enumerable.Range(1, rows).SelectMany(row => new[]
        {
            new SeatDto(3 * row - 2, row, 1, null),
            new SeatDto(3 * row - 1, row, 3, 3 * row),
            new SeatDto(3 * row, row, 4, 3 * row - 1),
        }).ToList();

    /// <summary>2+2: pair in columns 1–2, aisle in column 3, pair in columns 4–5.</summary>
    public static List<SeatDto> TwoPlusTwo(int rows) =>
        Enumerable.Range(1, rows).SelectMany(row => new[]
        {
            new SeatDto(4 * row - 3, row, 1, 4 * row - 2),
            new SeatDto(4 * row - 2, row, 2, 4 * row - 3),
            new SeatDto(4 * row - 1, row, 4, 4 * row),
            new SeatDto(4 * row, row, 5, 4 * row - 1),
        }).ToList();

    public static string NewBusTypeName() => $"Tip {Guid.NewGuid():N}"[..20];

    /// <summary>A random valid plate; collisions between tests are practically impossible.</summary>
    public static string NewPlate()
    {
        var letters = new string(Enumerable.Range(0, 3).Select(_ => (char)('A' + Random.Shared.Next(26))).ToArray());
        return $"{Random.Shared.Next(1, 82):00} {letters} {Random.Shared.Next(100, 99_999)}";
    }

    public static async Task<BusTypeDto> CreateBusTypeAsync(HttpClient client, string? name = null, List<SeatDto>? seats = null)
    {
        var response = await client.PostAsJsonAsync(
            "/api/company/bus-types", new SaveBusTypeRequest(name ?? NewBusTypeName(), seats ?? TwoPlusOne(3)), Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BusTypeDto>(Ct))!;
    }

    public static async Task<BusDto> CreateBusAsync(HttpClient client, Guid busTypeId, string? plate = null)
    {
        var response = await client.PostAsJsonAsync("/api/company/buses", new CreateBusRequest(plate ?? NewPlate(), busTypeId), Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BusDto>(Ct))!;
    }
}
