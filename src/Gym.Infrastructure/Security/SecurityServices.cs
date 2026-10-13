using System.Security.Cryptography;
using System.Text;
using Gym.Application.Abstractions;
using Gym.Domain.Organizations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Microsoft.Extensions.Options;

namespace Gym.Infrastructure.Security;

public sealed class SecurityOptions
{
    public const string Section = "Security";
    public string PhoneEncryptionKey { get; set; } = "";
}

public sealed class SnowflakeOptions
{
    public const string Section = "Snowflake";
    public int WorkerId { get; set; } = 1;
}

public sealed class IdentityPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _inner = new();

    public string Hash(string password) => _inner.HashPassword(new User(), password);

    public bool Verify(string passwordHash, string password)
    {
        if (string.IsNullOrEmpty(passwordHash))
            return false;
        var result = _inner.VerifyHashedPassword(new User(), passwordHash, password);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}

public sealed class AesPhoneProtector : IPhoneProtector
{
    private readonly byte[] _key;

    public AesPhoneProtector(IOptions<SecurityOptions> options)
    {
        if (string.IsNullOrWhiteSpace(options.Value.PhoneEncryptionKey))
            throw new InvalidOperationException("配置 Security:PhoneEncryptionKey 后才能加密手机号。");
        _key = Normalize(options.Value.PhoneEncryptionKey);
    }

    public string Encrypt(string phone)
    {
        using var aes = Aes.Create();
        aes.Key = _key;
        aes.GenerateIV();
        using var encryptor = aes.CreateEncryptor();
        var plain = Encoding.UTF8.GetBytes(phone);
        var cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
        return Convert.ToBase64String(aes.IV.Concat(cipher).ToArray());
    }

    public string Decrypt(string cipher)
    {
        var raw = Convert.FromBase64String(cipher);
        using var aes = Aes.Create();
        aes.Key = _key;
        aes.IV = raw[..16];
        using var decryptor = aes.CreateDecryptor();
        var plain = decryptor.TransformFinalBlock(raw, 16, raw.Length - 16);
        return Encoding.UTF8.GetString(plain);
    }

    public string Hash(string phone)
    {
        var bytes = HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(phone.Trim()));
        return Convert.ToHexString(bytes);
    }

    private static byte[] Normalize(string key)
    {
        try
        {
            var decoded = Convert.FromBase64String(key);
            if (decoded.Length is 16 or 24 or 32)
                return decoded;
        }
        catch (FormatException)
        {
        }

        var raw = Encoding.UTF8.GetBytes(key);
        if (raw.Length is 16 or 24 or 32)
            return raw;
        return SHA256.HashData(raw);
    }
}

public sealed class SnowflakeValueGenerator : ValueGenerator<long>
{
    public override bool GeneratesTemporaryValues => false;

    public override long Next(EntityEntry entry) => SnowflakeIdGenerator.Shared.Next();
}

public sealed class SnowflakeIdGenerator : IIdGenerator
{
    private const long Epoch = 1704067200000L;
    private const int SequenceBits = 12;
    private const long MaxSequence = (1L << SequenceBits) - 1;
    private readonly long _workerId;
    private readonly object _gate = new();
    private long _lastTimestamp = -1;
    private long _sequence;

    public static SnowflakeIdGenerator Shared { get; private set; } = new(1);

    public SnowflakeIdGenerator(IOptions<SnowflakeOptions> options) : this(Normalize(options.Value.WorkerId))
    {
        Shared = this;
    }

    public SnowflakeIdGenerator(int workerId) => _workerId = workerId;

    private static int Normalize(int worker) => worker is < 0 or > 1023 ? 1 : worker;

    public long Next()
    {
        lock (_gate)
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (timestamp < _lastTimestamp)
                timestamp = _lastTimestamp;
            if (timestamp == _lastTimestamp)
            {
                _sequence = (_sequence + 1) & MaxSequence;
                if (_sequence == 0)
                {
                    while (timestamp <= _lastTimestamp)
                        timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                }
            }
            else
            {
                _sequence = 0;
            }

            _lastTimestamp = timestamp;
            return ((timestamp - Epoch) << 22) | (_workerId << SequenceBits) | _sequence;
        }
    }
}
