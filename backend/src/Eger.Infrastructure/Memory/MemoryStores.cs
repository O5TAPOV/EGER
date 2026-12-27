using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Eger.Application.Abstractions;

namespace Eger.Infrastructure.Memory;

// Демонстраційний режим (EGER_DEMO=true) працює без Redis: ті самі сесії, коди 2FA
// і одноразові квитки зберігаються в пам'яті процесу. Після перезапуску вони зникають,
// тому всім доводиться увійти знову. Для робочого сервера цей варіант не годиться.
public sealed class MemoryKeyValueStore
{
    private sealed record Entry(string Value, DateTimeOffset ExpiresAt);

    private readonly ConcurrentDictionary<string, Entry> _items = new();
    private readonly object _counterGate = new();
    private int _writes;

    public void Set(string key, string value, TimeSpan ttl)
    {
        _items[key] = new Entry(value, DateTimeOffset.UtcNow + ttl);
        // Прострочені записи прибираємо зрідка, щоб пам'ять не росла.
        if (Interlocked.Increment(ref _writes) % 256 == 0)
            RemoveExpired();
    }

    public string? Get(string key)
    {
        if (!_items.TryGetValue(key, out var entry))
            return null;
        if (entry.ExpiresAt > DateTimeOffset.UtcNow)
            return entry.Value;
        _items.TryRemove(new KeyValuePair<string, Entry>(key, entry));
        return null;
    }

    public string? GetAndDelete(string key) =>
        _items.TryRemove(key, out var entry) && entry.ExpiresAt > DateTimeOffset.UtcNow ? entry.Value : null;

    public void Delete(string key) => _items.TryRemove(key, out _);

    public void DeleteByPrefix(string prefix)
    {
        foreach (var key in _items.Keys)
            if (key.StartsWith(prefix, StringComparison.Ordinal))
                _items.TryRemove(key, out _);
    }

    // Лічильник із терміном дії, що відраховується від першого збільшення (як INCR + EXPIRE у Redis).
    public int Increment(string key, TimeSpan ttl)
    {
        lock (_counterGate)
        {
            var current = Get(key);
            var next = (current is null ? 0 : int.Parse(current)) + 1;
            var expiresAt = current is null || !_items.TryGetValue(key, out var old)
                ? DateTimeOffset.UtcNow + ttl
                : old.ExpiresAt;
            _items[key] = new Entry(next.ToString(), expiresAt);
            return next;
        }
    }

    private void RemoveExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var pair in _items)
            if (pair.Value.ExpiresAt <= now)
                _items.TryRemove(pair);
    }
}

public sealed class MemorySessionStore : ISessionStore
{
    private readonly MemoryKeyValueStore _store;

    public MemorySessionStore(MemoryKeyValueStore store) => _store = store;

    public Task StoreAsync(string userId, string jti, TimeSpan ttl, CancellationToken ct = default)
    {
        _store.Set(Key(userId, jti), "1", ttl);
        return Task.CompletedTask;
    }

    public Task<bool> IsActiveAsync(string userId, string jti, CancellationToken ct = default) =>
        Task.FromResult(!string.IsNullOrEmpty(jti) && _store.Get(Key(userId, jti)) is not null);

    public Task RevokeSessionAsync(string userId, string jti, CancellationToken ct = default)
    {
        _store.Delete(Key(userId, jti));
        return Task.CompletedTask;
    }

    public Task RevokeAsync(string userId, CancellationToken ct = default)
    {
        _store.DeleteByPrefix($"session:{userId}:");
        return Task.CompletedTask;
    }

    private static string Key(string userId, string jti) => $"session:{userId}:{jti}";
}

public sealed class MemoryTwoFactorService : ITwoFactorService
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    private readonly MemoryKeyValueStore _store;
    private readonly ITelegramNotifier _telegram;
    private readonly IEmailSender _email;

    public MemoryTwoFactorService(MemoryKeyValueStore store, ITelegramNotifier telegram, IEmailSender email)
    {
        _store = store;
        _telegram = telegram;
        _email = email;
    }

    public async Task IssueAsync(string userId, TwoFactorChannel channel, string destination, CancellationToken ct = default)
    {
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        _store.Set(CodeKey(userId), code, CodeLifetime);
        _store.Delete(AttemptsKey(userId));
        try
        {
            if (channel == TwoFactorChannel.Email)
                await _email.SendAuthCodeAsync(destination, code, ct);
            else
                await _telegram.SendAuthCodeAsync(destination, code, ct);
        }
        catch
        {
            _store.Delete(CodeKey(userId));
            throw;
        }
    }

    public Task<bool> VerifyAsync(string userId, string code, CancellationToken ct = default)
    {
        if (code.Length != 6 || !code.All(char.IsDigit))
            return Task.FromResult(false);

        var expected = _store.Get(CodeKey(userId));
        if (expected is null)
            return Task.FromResult(false);

        var matches = expected.Length == code.Length &&
                      CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(code));
        if (!matches)
        {
            if (_store.Increment(AttemptsKey(userId), CodeLifetime) >= MaxAttempts)
            {
                _store.Delete(CodeKey(userId));
                _store.Delete(AttemptsKey(userId));
            }
            return Task.FromResult(false);
        }

        _store.Delete(CodeKey(userId));
        _store.Delete(AttemptsKey(userId));
        return Task.FromResult(true);
    }

    private static string CodeKey(string userId) => $"2fa:{userId}";
    private static string AttemptsKey(string userId) => $"2fa-attempts:{userId}";
}

public sealed class MemoryLoginChallengeStore : ILoginChallengeStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly MemoryKeyValueStore _store;

    public MemoryLoginChallengeStore(MemoryKeyValueStore store) => _store = store;

    public Task<string> CreateAsync(string userId, CancellationToken ct = default)
    {
        var challengeId = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        _store.Set(Key(challengeId), userId, Lifetime);
        return Task.FromResult(challengeId);
    }

    public Task<string?> GetUserIdAsync(string challengeId, CancellationToken ct = default) =>
        Task.FromResult(string.IsNullOrWhiteSpace(challengeId) || challengeId.Length != 64
            ? null
            : _store.Get(Key(challengeId)));

    public Task RemoveAsync(string challengeId, CancellationToken ct = default)
    {
        _store.Delete(Key(challengeId));
        return Task.CompletedTask;
    }

    private static string Key(string challengeId) => $"login-challenge:{challengeId}";
}

public sealed class MemoryTelegramLinkStore : ITelegramLinkStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly MemoryKeyValueStore _store;

    public MemoryTelegramLinkStore(MemoryKeyValueStore store) => _store = store;

    public Task<string> CreateAsync(string userId, CancellationToken ct = default)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        _store.Set(Key(token), userId, Lifetime);
        return Task.FromResult(token);
    }

    public Task<string?> ConsumeAsync(string token, CancellationToken ct = default) =>
        Task.FromResult(string.IsNullOrWhiteSpace(token) || token.Length != 32 || !token.All(Uri.IsHexDigit)
            ? null
            : _store.GetAndDelete(Key(token)));

    private static string Key(string token) => $"telegram-link:{token}";
}
