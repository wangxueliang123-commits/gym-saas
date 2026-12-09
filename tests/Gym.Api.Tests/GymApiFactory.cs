using Gym.Application.Abstractions;
using Gym.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Gym.Api.Tests;

public sealed class GymApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = "gym-tests-" + Guid.NewGuid().ToString("N");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = "TESTING-ONLY-KEY-CHANGE-ME-32CHARS!",
                ["Security:PhoneEncryptionKey"] = "TESTING-ONLY-phone-key",
                ["Seed:Enabled"] = "true",
                ["Seed:Migrate"] = "false",
                ["Seed:AdminPassword"] = "Passw0rd!",
                ["RateLimiting:PermitLimit"] = "100000",
                ["RateLimiting:AuthPermitLimit"] = "100000",
                ["ConnectionStrings:Redis"] = "",
                ["ConnectionStrings:SqlServer"] = "",
                ["Payments:Wechat:NotifySecret"] = "test-notify-secret",
                ["Esign:NotifySecret"] = "test-esign-secret"
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<GymDbContext>));
            services.RemoveAll(typeof(DbContextOptions));
            services.RemoveAll(typeof(GymDbContext));
            services.RemoveAll(typeof(IGymDbContext));
            services.AddDbContext<GymDbContext>(options => options.UseInMemoryDatabase(_databaseName));
            services.AddScoped<IGymDbContext>(sp => sp.GetRequiredService<GymDbContext>());
        });
    }
}
