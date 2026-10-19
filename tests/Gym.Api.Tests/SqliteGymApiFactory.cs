using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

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
