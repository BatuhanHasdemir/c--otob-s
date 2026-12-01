using BusTicket.Application.Auth;
using BusTicket.Infrastructure.Identity;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BusTicket.IntegrationTests.Auth;

public sealed class IdentitySeedTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Startup_seeds_roles_and_the_platform_admin_once()
    {
        _ = factory.CreateClient(); // starts the host, which runs the seeder

        // Running the seeder again (as on every restart) must not create duplicates or fail.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(TestContext.Current.CancellationToken);
        }

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var roleManager = verifyScope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = verifyScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var roleNames = await roleManager.Roles.Select(r => r.Name).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(Roles.All.Order(), roleNames.Order());

        var admins = await userManager.GetUsersInRoleAsync(Roles.PlatformAdmin);
        var admin = Assert.Single(admins);
        Assert.Equal(BusTicketApiFactory.PlatformAdminEmail, admin.Email);
        Assert.True(admin.IsActive);
    }
}
