using Gym.Application.Abstractions;
using Gym.Shared;
using Microsoft.EntityFrameworkCore;

namespace Gym.Worker.Jobs;

public sealed class CardExpiryReminderJob
{
    private readonly IGymDbContext _db;
    private readonly ILogger<CardExpiryReminderJob> _logger;
    private readonly TimeProvider _time;

    public CardExpiryReminderJob(IGymDbContext db, ILogger<CardExpiryReminderJob> logger, TimeProvider time)
    {
        _db = db;
        _logger = logger;
        _time = time;
    }

    public async Task Execute()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var until = now.AddDays(7);
        var expiring = await _db.MemberCards.IgnoreQueryFilters()
            .Where(card => !card.IsDeleted
                && card.Status == Statuses.Active
                && card.EndAt != null
                && card.EndAt >= now
                && card.EndAt <= until)
            .Select(card => new { card.Id, card.TenantId, card.StoreId, card.MemberId, card.EndAt })
            .Take(500)
            .ToListAsync();

        _logger.LogInformation("Card expiry reminder matched {Count} cards ending within 7 days", expiring.Count);
        foreach (var card in expiring)
        {
            _logger.LogInformation(
                "Card {CardId} for member {MemberId} at tenant {TenantId} store {StoreId} expires at {EndAt}",
                card.Id, card.MemberId, card.TenantId, card.StoreId, card.EndAt);
        }
    }
}
