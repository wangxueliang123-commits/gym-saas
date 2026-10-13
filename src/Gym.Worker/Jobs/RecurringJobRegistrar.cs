using Hangfire;

namespace Gym.Worker.Jobs;

public sealed class RecurringJobRegistrar : IHostedService
{
    private readonly ILogger<RecurringJobRegistrar> _logger;

    public RecurringJobRegistrar(ILogger<RecurringJobRegistrar> logger) => _logger = logger;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        RecurringJob.AddOrUpdate<CardExpiryReminderJob>(
            "card-expiry-reminder",
            job => job.Execute(),
            Cron.Daily(9),
            new RecurringJobOptions { TimeZone = ChinaTimeZone() });
        _logger.LogInformation("Registered Hangfire job card-expiry-reminder at 09:00 Asia/Shanghai");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static TimeZoneInfo ChinaTimeZone()
    {
        foreach (var id in new[] { "Asia/Shanghai", "China Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.Utc;
    }
}

public sealed class HangfireNotConfiguredHost : IHostedService
{
    private readonly ILogger<HangfireNotConfiguredHost> _logger;
    public HangfireNotConfiguredHost(ILogger<HangfireNotConfiguredHost> logger) => _logger = logger;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogWarning("ConnectionStrings:SqlServer 为空，未启动 Hangfire。配置连接字符串后会注册 card-expiry-reminder。");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
