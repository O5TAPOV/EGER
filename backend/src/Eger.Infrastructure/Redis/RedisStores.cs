using System.Security.Cryptography;
using System.Text;
using Eger.Application.Abstractions;
using StackExchange.Redis;

namespace Eger.Infrastructure.Redis;

public class RedisSessionStore : ISessionStore
{
    private readonly IDatabase _db;

    public RedisSessionStore(IConnectionMultiplexer multiplexer) => _db = multiplexer.GetDatabase();

    // Кожен вхід — окрема сесія (ключ на jti), тож вхід з телефону не викидає з ноутбука.
    // Множина eger:sessions:{userId} потрібна, щоб відкликати всі сесії користувача разом.
    public async Task StoreAsync(string userId, string jti, TimeSpan ttl, CancellationToken ct = default)
    {
        await _db.StringSetAsync(SessionKey(userId, jti), "1", ttl);
        await _db.SetAddAsync(IndexKey(userId), jti);
        await _db.KeyExpireAsync(IndexKey(userId), ttl);
    }

    public async Task<bool> IsActiveAsync(string userId, string jti, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(jti))
            return false;
        return await _db.KeyExistsAsync(SessionKey(userId, jti));
    }

    public async Task RevokeSessionAsync(string userId, string jti, CancellationToken ct = default)
    {
        await _db.KeyDeleteAsync(SessionKey(userId, jti));
        await _db.SetRemoveAsync(IndexKey(userId), jti);
    }

    public async Task RevokeAsync(string userId, CancellationToken ct = default)
    {
        var jtis = await _db.SetMembersAsync(IndexKey(userId));
        var keys = jtis
            .Select(jti => (RedisKey)SessionKey(userId, jti.ToString()))
            .Append((RedisKey)IndexKey(userId))
            .ToArray();
        await _db.KeyDeleteAsync(keys);
    }

    private static string SessionKey(string userId, string jti) => $"eger:session:{userId}:{jti}";
    private static string IndexKey(string userId) => $"eger:sessions:{userId}";
}

public class RedisTwoFactorService : ITwoFactorService
{
    private readonly IDatabase _db;
    private readonly ITelegramNotifier _telegram;
    private readonly IEmailSender _email;

    public RedisTwoFactorService(IConnectionMultiplexer multiplexer, ITelegramNotifier telegram, IEmailSender email)
    {
        _db = multiplexer.GetDatabase();
        _telegram = telegram;
        _email = email;
    }

    public async Task IssueAsync(string userId, TwoFactorChannel channel, string destination, CancellationToken ct = default)
    {
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var key = Key(userId);
        await _db.StringSetAsync(key, code, CodeLifetime);
        await _db.KeyDeleteAsync(AttemptsKey(userId));
        try
        {
            if (channel == TwoFactorChannel.Email)
                await _email.SendAuthCodeAsync(destination, code, ct);
            else
                await _telegram.SendAuthCodeAsync(destination, code, ct);
        }
        catch
        {
            await _db.KeyDeleteAsync(key);
            throw;
        }
    }

    public async Task<bool> VerifyAsync(string userId, string code, CancellationToken ct = default)
    {
        if (code.Length != 6 || !code.All(char.IsDigit))
            return false;

        var stored = await _db.StringGetAsync(Key(userId));
        if (!stored.HasValue)
            return false;

        var expected = stored.ToString();
        var matches = expected.Length == code.Length &&
                      CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(code));
        if (!matches)
        {
            // 6 цифр — це лише мільйон варіантів, тому після кількох промахів код згорає.
            var attempts = await _db.StringIncrementAsync(AttemptsKey(userId));
            if (attempts == 1)
                await _db.KeyExpireAsync(AttemptsKey(userId), CodeLifetime);
            if (attempts >= MaxAttempts)
                await _db.KeyDeleteAsync(new RedisKey[] { Key(userId), AttemptsKey(userId) });
            return false;
        }

        await _db.KeyDeleteAsync(new RedisKey[] { Key(userId), AttemptsKey(userId) });
        return true;
    }

    private const int MaxAttempts = 5;
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    private static string Key(string userId) => $"eger:2fa:{userId}";
    private static string AttemptsKey(string userId) => $"eger:2fa-attempts:{userId}";
}

public class RedisTelegramLinkStore : ITelegramLinkStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly IDatabase _db;

    public RedisTelegramLinkStore(IConnectionMultiplexer multiplexer) => _db = multiplexer.GetDatabase();

    public async Task<string> CreateAsync(string userId, CancellationToken ct = default)
    {
        // Telegram пропускає в start-параметрі лише [A-Za-z0-9_-] до 64 символів.
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        await _db.StringSetAsync(Key(token), userId, Lifetime);
        return token;
    }

    public async Task<string?> ConsumeAsync(string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length != 32 || !token.All(Uri.IsHexDigit))
            return null;
        var stored = await _db.StringGetDeleteAsync(Key(token));
        return stored.HasValue ? stored.ToString() : null;
    }

    private static string Key(string token) => $"eger:telegram-link:{token}";
}

public class RedisLoginChallengeStore : ILoginChallengeStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly IDatabase _db;

    public RedisLoginChallengeStore(IConnectionMultiplexer multiplexer) => _db = multiplexer.GetDatabase();

    public async Task<string> CreateAsync(string userId, CancellationToken ct = default)
    {
        var challengeId = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        await _db.StringSetAsync(Key(challengeId), userId, Lifetime);
        return challengeId;
    }

    public async Task<string?> GetUserIdAsync(string challengeId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(challengeId) || challengeId.Length != 64)
            return null;
        var stored = await _db.StringGetAsync(Key(challengeId));
        return stored.HasValue ? stored.ToString() : null;
    }

    public Task RemoveAsync(string challengeId, CancellationToken ct = default) =>
        _db.KeyDeleteAsync(Key(challengeId));

    private static string Key(string challengeId) => $"eger:login-challenge:{challengeId}";
}
