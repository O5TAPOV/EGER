using Eger.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;

namespace Eger.Infrastructure.Telegram;

public class TelegramLinkHostedService : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<TelegramLinkHostedService> _logger;

    public TelegramLinkHostedService(
        IConfiguration configuration,
        IServiceScopeFactory scopes,
        ILogger<TelegramLinkHostedService> logger)
    {
        _configuration = configuration;
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var token = _configuration["Telegram:BotToken"];
        if (string.IsNullOrWhiteSpace(token))
        {
            _logger.LogInformation("TELEGRAM_BOT_TOKEN не задано. Прив'язку Chat ID через бота вимкнено.");
            return;
        }

        var bot = new TelegramBotClient(token);
        var offset = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var updates = await bot.GetUpdates(offset: offset, timeout: 20, cancellationToken: stoppingToken);
                foreach (var update in updates)
                {
                    offset = update.Id + 1;
                    var text = update.Message?.Text;
                    if (string.IsNullOrWhiteSpace(text) || !text.StartsWith("/start", StringComparison.Ordinal))
                        continue;

                    var chatId = update.Message!.Chat.Id;
                    var reply = await HandleStartAsync(text["/start".Length..].Trim(), chatId, stoppingToken);
                    await bot.SendMessage(chatId, reply, cancellationToken: stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Помилка опитування Telegram");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    // "/start" без параметра — просто показати Chat ID.
    // "/start <код>" — прийшли з кнопки в кабінеті, прив'язуємо чат до акаунта автоматично.
    private async Task<string> HandleStartAsync(string payload, long chatId, CancellationToken ct)
    {
        var manual = $"Ваш Telegram Chat ID: {chatId}. Вставте його в кабінеті EGER, щоб увімкнути двофакторну автентифікацію.";
        if (payload.Length == 0 || payload.StartsWith('@'))
            return manual;

        using var scope = _scopes.CreateScope();
        var links = scope.ServiceProvider.GetRequiredService<ITelegramLinkStore>();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var userId = await links.ConsumeAsync(payload, ct);
        var user = userId is null ? null : await users.GetByIdAsync(userId, ct);
        if (user is null)
            return "Посилання застаріло або вже використане. Натисніть «Прив'язати Telegram» у кабінеті EGER ще раз.\n\n" + manual;

        user.TelegramChatId = chatId.ToString();
        await users.UpdateAsync(user, ct);
        _logger.LogInformation("Telegram прив'язано до користувача {UserId}", user.Id);
        return "Готово! Telegram прив'язано до вашого акаунта EGER. Поверніться в кабінет і увімкніть двофакторну перевірку.";
    }
}
