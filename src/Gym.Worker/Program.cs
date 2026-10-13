using Gym.Application.Abstractions;
using Gym.Infrastructure;
using Gym.Worker.Jobs;
using Hangfire;
using Hangfire.SqlServer;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(options => options.ServiceName = "GymWorker");
builder.Services.AddSingleton<ITenantContext, SystemTenantContext>();
builder.Services.AddInfrastructure(builder.Configuration);

var sql = builder.Configuration.GetConnectionString("SqlServer");
if (!string.IsNullOrWhiteSpace(sql))
{
    builder.Services.AddHangfire(configuration => configuration
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseSqlServerStorage(sql, new SqlServerStorageOptions
        {
            CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
            SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
            QueuePollInterval = TimeSpan.FromSeconds(15),
            UseRecommendedIsolationLevel = true,
            DisableGlobalLocks = true,
            PrepareSchemaIfNecessary = true
        }));
    builder.Services.AddHangfireServer();
    builder.Services.AddHostedService<RecurringJobRegistrar>();
}
else
{
    builder.Services.AddHostedService<HangfireNotConfiguredHost>();
}

var host = builder.Build();
host.Run();
