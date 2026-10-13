namespace Gym.Domain.Common;

public abstract class TenantEntity : BaseEntity
{
    public long TenantId { get; set; }
    public long StoreId { get; set; }
}
