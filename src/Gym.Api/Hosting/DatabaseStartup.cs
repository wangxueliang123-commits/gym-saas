using Gym.Application.Abstractions;
using Gym.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Gym.Api.Hosting;

public static class DatabaseStartup
{
    public static async Task SeedDevelopmentDataAsync(this WebApplication app)
    {
        var enabled = app.Configuration.GetValue<bool>("Seed:Enabled") || app.Environment.IsEnvironment("Testing");
        if (!enabled)
            return;

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
        if (db.Database.IsSqlite())
        {
            // SQL Server 迁移不能套到 SQLite。开发预览用模型建库。
            await db.Database.EnsureCreatedAsync();
        }
        else if (db.Database.IsRelational())
        {
            if (app.Configuration.GetValue<bool>("Seed:Migrate"))
                await db.Database.MigrateAsync();
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        await DevDataSeeder.SeedAsync(db, passwords, app.Configuration);
    }
}
