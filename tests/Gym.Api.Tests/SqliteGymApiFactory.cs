using Gym.Application.Abstractions;
using Gym.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Gym.Api.Tests;

public sealed class SqliteGymApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"gym-sqlite-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Sqlite",
                ["ConnectionStrings:Sqlite"] = $"Data Source={_databasePath}",
                ["Jwt:SigningKey"] = "TESTING-ONLY-KEY-CHANGE-ME-32CHARS!",
                ["Security:PhoneEncryptionKey"] = "TESTING-ONLY-phone-key",
                ["Seed:Enabled"] = "true",
                ["Seed:Migrate"] = "false",
                ["Seed:AdminPassword"] = "Passw0rd!",
                ["RateLimiting:PermitLimit"] = "100000",
                ["RateLimiting:AuthPermitLimit"] = "100000",
                ["ConnectionStrings:Redis"] = "",
                ["ConnectionStrings:SqlServer"] = ""
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<GymDbContext>));
            services.RemoveAll(typeof(DbContextOptions));
            services.RemoveAll(typeof(GymDbContext));
            services.RemoveAll(typeof(IGymDbContext));
            services.AddDbContext<GymDbContext>(options => options.UseSqlite($"Data Source={_databasePath}"));
            services.AddScoped<IGymDbContext>(sp => sp.GetRequiredService<GymDbContext>());
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _databasePath + suffix;
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}
