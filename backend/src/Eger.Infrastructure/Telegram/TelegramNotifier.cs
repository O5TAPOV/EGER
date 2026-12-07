using Eger.Application.Abstractions;
using Eger.Application.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace Eger.Infrastructure.Telegram;

public class TelegramNotifier : ITelegramNotifier
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<TelegramNotifier> _logger;

    public TelegramNotifier(IConfiguration configuration, ILogger<TelegramNotifier> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendAuthCodeAsync(string chatId, string code, CancellationToken ct = default)
    {
        if (!long.TryParse(chatId, out var parsed) || parsed <= 0)
            throw new AppException(400, "Некоректний Telegram Chat ID");

        var token = _configuration["Telegram:BotToken"];
        if (string.IsNullOrWhiteSpace(token))
            throw new AppException(503, "Telegram-бот не налаштовано. Задайте змінну TELEGRAM_BOT_TOKEN.");

        // <code> у Telegram копіюється натисканням, а кнопка копіює код у буфер одним дотиком.
        var safe = WebUtility.HtmlEncode(code);
        var text =
            "🔐 <b>Вхід в EGER</b>\n\n" +
            $"Ваш код: <code>{safe}</code>\n\n" +
            "Дійсний 5 хвилин і спрацює лише один раз.\n" +
            "<i>Якщо ви не входили в EGER, проігноруйте це повідомлення.</i>";
        var keyboard = new InlineKeyboardMarkup(InlineKeyboardButton.WithCopyText("📋 Скопіювати код", code));
        try
        {
            var bot = new TelegramBotClient(token);
            await bot.SendMessage(parsed, text, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не вдалося надіслати код двофакторної перевірки в Telegram");
            throw new AppException(503, "Не вдалося надіслати код у Telegram. Перевірте токен бота та Chat ID.");
        }
    }
}
