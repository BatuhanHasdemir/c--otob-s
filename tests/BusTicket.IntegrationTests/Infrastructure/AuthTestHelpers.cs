using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BusTicket.Application.Auth;
using BusTicket.Application.Contracts.Auth;
using BusTicket.Domain.Companies;
using BusTicket.Infrastructure.Identity;
using BusTicket.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BusTicket.IntegrationTests.Infrastructure;

public sealed record TestUser(Guid Id, string Email, string Password, Guid? CompanyId = null);

public static class AuthTestHelpers
{
    public const string DefaultPassword = "correct-horse-battery";

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static string NewEmail(string prefix = "user") => $"{prefix}-{Guid.NewGuid():N}@busticket.test";

    public static async Task<AuthResponse> RegisterAsync(HttpClient client, string? email = null, string password = DefaultPassword)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email ?? NewEmail(), password, "Test Yolcu"),
            Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
    }

    public static Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password), Ct);

    public static async Task<AuthResponse> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await PostLoginAsync(client, email, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
    }

    public static Task<HttpResponseMessage> PostRefreshAsync(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refreshToken), Ct);

    public static HttpClient CreateAuthenticatedClient(this BusTicketApiFactory factory, string accessToken)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    /// <summary>Inserts a company directly (the admin API is tested separately).</summary>
    public static async Task<Guid> CreateCompanyAsync(BusTicketApiFactory factory, bool isActive = true)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var company = Company.Create($"Test Firma {Guid.NewGuid():N}");
        if (!isActive)
        {
            company.Deactivate();
        }

        db.Companies.Add(company);
        await db.SaveChangesAsync(Ct);
        return company.Id;
    }

    /// <summary>
    /// Creates a user directly through Identity (roles other than Passenger cannot self-register).
    /// A CompanyAdmin without an explicit company gets a fresh active company.
    /// </summary>
    public static async Task<TestUser> CreateUserAsync(
        BusTicketApiFactory factory, string role, Guid? companyId = null, bool isActive = true)
    {
        if (role == Roles.CompanyAdmin && companyId is null)
        {
            companyId = await CreateCompanyAsync(factory);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = NewEmail(role.ToLowerInvariant());
        var user = new ApplicationUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            FullName = $"Test {role}",
            CompanyId = companyId,
            IsActive = isActive,
            CreatedAtUtc = DateTime.UtcNow,
        };

        Assert.True((await userManager.CreateAsync(user, DefaultPassword)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded);
        return new TestUser(user.Id, email, DefaultPassword, companyId);
    }

    public static async Task SetActiveAsync(BusTicketApiFactory factory, Guid userId, bool isActive)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId.ToString());
        Assert.NotNull(user);
        user.IsActive = isActive;
        Assert.True((await userManager.UpdateAsync(user)).Succeeded);
    }

    /// <summary>Builds a token by hand (to test tampered, expired or claim-less tokens).</summary>
    public static string CreateToken(
        BusTicketApiFactory factory,
        IDictionary<string, object> claims,
        string? signingKey = null,
        string? issuer = null,
        DateTime? expiresUtc = null)
    {
        var jwt = factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        var expires = expiresUtc ?? DateTime.UtcNow.AddMinutes(5);
        var key = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(signingKey ?? jwt.SigningKey));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer ?? jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = expires.AddMinutes(-10),
            NotBefore = expires.AddMinutes(-10),
            Expires = expires,
            Claims = claims,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        });
    }

    public static Dictionary<string, object> ClaimsFor(Guid userId, string role, Guid? companyId = null)
    {
        var claims = new Dictionary<string, object>
        {
            [AuthClaims.Subject] = userId.ToString(),
            [AuthClaims.Email] = "crafted@busticket.test",
            [AuthClaims.Role] = role,
            [AuthClaims.JwtId] = Guid.NewGuid().ToString(),
        };
        if (companyId is not null)
        {
            claims[AuthClaims.CompanyId] = companyId.Value.ToString();
        }

        return claims;
    }

    public static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync(Ct);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
