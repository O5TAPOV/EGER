using Eger.Domain.Entities;

namespace Eger.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface IJwtTokenService
{
    Task<string> CreateTokenAsync(User user, string? fullName, CancellationToken ct = default);
}

public interface ISessionStore
{
    Task StoreAsync(string userId, string jti, TimeSpan ttl, CancellationToken ct = default);
    Task<bool> IsActiveAsync(string userId, string jti, CancellationToken ct = default);
    Task RevokeSessionAsync(string userId, string jti, CancellationToken ct = default);
    Task RevokeAsync(string userId, CancellationToken ct = default);
}

public enum TwoFactorChannel
{
    Telegram,
    Email
}

public interface ITwoFactorService
{
    Task IssueAsync(string userId, TwoFactorChannel channel, string destination, CancellationToken ct = default);
    Task<bool> VerifyAsync(string userId, string code, CancellationToken ct = default);
}

// Одноразовий квиток між "пароль правильний" і "код підтверджено".
// Без нього /2fa/send і /verify-2fa можна було викликати, знаючи лише userId.
public interface ILoginChallengeStore
{
    Task<string> CreateAsync(string userId, CancellationToken ct = default);
    Task<string?> GetUserIdAsync(string challengeId, CancellationToken ct = default);
    Task RemoveAsync(string challengeId, CancellationToken ct = default);
}

// Одноразовий код для посилання t.me/<бот>?start=<код>: бот за ним сам прив'язує чат до акаунта.
public interface ITelegramLinkStore
{
    Task<string> CreateAsync(string userId, CancellationToken ct = default);
    Task<string?> ConsumeAsync(string token, CancellationToken ct = default);
}

public interface ITelegramNotifier
{
    Task SendAuthCodeAsync(string chatId, string code, CancellationToken ct = default);
}

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendAuthCodeAsync(string email, string code, CancellationToken ct = default);
}
