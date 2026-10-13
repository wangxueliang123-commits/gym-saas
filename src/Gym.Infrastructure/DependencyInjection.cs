using Gym.Application.Abstractions;
using Gym.Infrastructure.Adapters;
using Gym.Infrastructure.Caching;
using Gym.Infrastructure.Persistence;
using Gym.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.Section));
        services.Configure<SnowflakeOptions>(configuration.GetSection(SnowflakeOptions.Section));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator, SnowflakeIdGenerator>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<IPhoneProtector, AesPhoneProtector>();
        services.AddSingleton<IDomainEventDispatcher, LoggingDomainEventDispatcher>();
        services.AddSingleton<IDeviceAdapter, NullDeviceAdapter>();
        services.AddSingleton<IPaymentGateway, NullPaymentGateway>();

        var redis = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(redis))
            services.AddSingleton<ICacheService, MemoryCacheService>();
        else
            services.AddSingleton<ICacheService>(_ => new RedisCacheService(redis));

        var sql = configuration.GetConnectionString("SqlServer");
        if (string.IsNullOrWhiteSpace(sql))
            sql = "Server=(localdb)\\mssqllocaldb;Database=GymSaaS;Trusted_Connection=True;TrustServerCertificate=True";

        services.AddDbContext<GymDbContext>(options => options.UseSqlServer(sql));
        services.AddScoped<IGymDbContext>(sp => sp.GetRequiredService<GymDbContext>());
        return services;
    }
}
