using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Gym.Application.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Gym.Api.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "gym-saas";
    public string Audience { get; set; } = "gym-saas";
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 120;
    public int RefreshTokenDays { get; set; } = 14;
}

public sealed class JwtTokenService : ITokenService
{
    private readonly JwtOptions _options;

    public JwtTokenService(IOptions<JwtOptions> options) => _options = options.Value;

    public AccessToken CreateAccessToken(TokenDescriptor descriptor)
    {
        var minutes = _options.AccessTokenMinutes <= 0 ? 120 : _options.AccessTokenMinutes;
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(ClaimTypes.NameIdentifier, descriptor.UserId.ToString()),
            new(ClaimTypes.Name, descriptor.UserName),
            new("tenant_id", descriptor.TenantId.ToString()),
            new("actor", string.IsNullOrWhiteSpace(descriptor.Actor) ? "staff" : descriptor.Actor)
        };
        claims.AddRange(descriptor.Roles.Distinct().Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(descriptor.Permissions.Distinct().Select(permission => new Claim("permission", permission)));
        claims.AddRange(descriptor.StoreIds.Distinct().Select(storeId => new Claim("store_id", storeId.ToString())));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(minutes),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), minutes * 60);
    }
}
