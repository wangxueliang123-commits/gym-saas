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
        services.AddSingleton<ISmsProvider, StubSmsProvider>();
        services.AddSingleton<IStaffSmsOptions>(sp => StaffSmsOptions.FromConfiguration(sp.GetRequiredService<IConfiguration>()));
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<INotifySignatureVerifier, HmacNotifySignatureVerifier>();
        services.AddSingleton<IWeChatMessageProvider, StubWeChatMessageProvider>();
        services.AddSingleton<IContractSigner, StubContractSigner>();

        var redis = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(redis))
            services.AddSingleton<ICacheService, MemoryCacheService>();
        else
            services.AddSingleton<ICacheService>(_ => new RedisCacheService(redis));

        var provider = configuration["Database:Provider"];
        if (string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var environment = configuration["ASPNETCORE_ENVIRONMENT"]
                ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            if (string.Equals(environment, "Production", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Database:Provider=Sqlite 只能用于开发预览。生产环境请使用 SQL Server。");

            var sqlite = configuration.GetConnectionString("Sqlite");
            if (string.IsNullOrWhiteSpace(sqlite))
                sqlite = "Data Source=gym-dev.db";
            services.AddDbContext<GymDbContext>(options => options.UseSqlite(sqlite));
        }
        else
        {
            var sql = configuration.GetConnectionString("SqlServer");
            if (string.IsNullOrWhiteSpace(sql))
                sql = "Server=(localdb)\\mssqllocaldb;Database=GymSaaS;Trusted_Connection=True;TrustServerCertificate=True";
            services.AddDbContext<GymDbContext>(options => options.UseSqlServer(sql));
        }
        services.AddScoped<IGymDbContext>(sp => sp.GetRequiredService<GymDbContext>());
        return services;
    }
}
