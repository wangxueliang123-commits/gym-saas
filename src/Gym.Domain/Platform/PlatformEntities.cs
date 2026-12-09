using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Platform;

[Table("Plans")]
public class Plan : BaseEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal PriceYear { get; set; }
    public int MaxStores { get; set; } = 1;
    public string? Features { get; set; }
    public string Status { get; set; } = Statuses.Active;
}

[Table("Announcements")]
public class Announcement : BaseEntity
{
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public string Status { get; set; } = "published";
    public DateTime? PublishAt { get; set; }
    public DateTime? ExpireAt { get; set; }
}
