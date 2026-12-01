using System.Net;
using BusTicket.Application.Auth;
using BusTicket.Infrastructure.Identity;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;

namespace BusTicket.IntegrationTests.Auth;

public sealed class LoginTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Login_with_correct_credentials_returns_tokens()
    {
        var email = NewEmail();
        await RegisterAsync(factory.CreateClient(), email);

        var auth = await LoginAsync(factory.CreateClient(), email, DefaultPassword);

        Assert.Equal(email, auth.User.Email);
        Assert.False(string.IsNullOrEmpty(auth.AccessToken));
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_generic_401()
    {
        var email = NewEmail();
        await RegisterAsync(factory.CreateClient(), email);

        var wrongPassword = await PostLoginAsync(factory.CreateClient(), email, "definitely-wrong-password");
        var unknownEmail = await PostLoginAsync(factory.CreateClient(), NewEmail("nobody"), DefaultPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal("invalid_credentials", await ReadErrorCodeAsync(wrongPassword));
        Assert.Equal("invalid_credentials", await ReadErrorCodeAsync(unknownEmail));
    }

    [Fact]
    public async Task Five_failed_attempts_lock_the_account_for_ten_minutes()
    {
        var user = await CreateUserAsync(factory, Roles.Passenger);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failed = await PostLoginAsync(factory.CreateClient(), user.Email, "wrong-password-attempt");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        // Even the correct password is refused while locked, with the same generic error.
        var locked = await PostLoginAsync(factory.CreateClient(), user.Email, user.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal("invalid_credentials", await ReadErrorCodeAsync(locked));

        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var stored = await userManager.FindByIdAsync(user.Id.ToString());
        Assert.NotNull(stored?.LockoutEnd);
        var remaining = stored.LockoutEnd.Value - DateTimeOffset.UtcNow;
        Assert.InRange(remaining, TimeSpan.FromMinutes(9), TimeSpan.FromMinutes(10));
    }

    [Fact]
    public async Task Successful_login_resets_the_failure_count()
    {
        var user = await CreateUserAsync(factory, Roles.Passenger);
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await PostLoginAsync(factory.CreateClient(), user.Email, "wrong-password-attempt");
        }

        await LoginAsync(factory.CreateClient(), user.Email, user.Password);
        await PostLoginAsync(factory.CreateClient(), user.Email, "wrong-password-attempt");

        // 4 + 1 failures with a success in between: not locked.
        await LoginAsync(factory.CreateClient(), user.Email, user.Password);
    }

    [Fact]
    public async Task Inactive_user_cannot_log_in()
    {
        var user = await CreateUserAsync(factory, Roles.CompanyAdmin, companyId: Guid.NewGuid(), isActive: false);

        var response = await PostLoginAsync(factory.CreateClient(), user.Email, user.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_credentials", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Seeded_platform_admin_can_log_in()
    {
        var auth = await LoginAsync(
            factory.CreateClient(), BusTicketApiFactory.PlatformAdminEmail, BusTicketApiFactory.PlatformAdminPassword);

        Assert.Equal(Roles.PlatformAdmin, auth.User.Role);
    }
}
