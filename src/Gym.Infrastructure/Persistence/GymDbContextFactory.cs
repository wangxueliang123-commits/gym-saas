using Gym.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Gym.Infrastructure.Persistence;

public sealed class GymDbContextFactory : IDesignTimeDbContextFactory<GymDbContext>
{
    public GymDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<GymDbContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=GymSaaS;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new GymDbContext(options, new SystemTenantContext(), new DesignTimeIds(), TimeProvider.System);
    }

    private sealed class DesignTimeIds : IIdGenerator
    {
        public long Next() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }
}
