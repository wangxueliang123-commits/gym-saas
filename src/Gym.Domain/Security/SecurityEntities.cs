using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Security;

[Table("RefreshTokens")]
public class RefreshToken : TenantEntity
{
    public long UserId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? ReplacedByHash { get; set; }
}

[Table("IdempotencyRecords")]
public class IdempotencyRecord : TenantEntity
{
    public string Key { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = "";
    public string? ResponseContentType { get; set; }
    public DateTime ExpiresAt { get; set; }
}
