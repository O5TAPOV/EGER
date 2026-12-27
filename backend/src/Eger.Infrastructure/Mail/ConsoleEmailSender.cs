using Eger.Application.Abstractions;

namespace Eger.Infrastructure.Mail;

// Демонстраційний режим: замість справжнього листа код друкується у вікні консолі,
// щоб двофакторний вхід можна було спробувати без поштового сервера й інтернету.
public sealed class ConsoleEmailSender : IEmailSender
{
    public bool IsConfigured => true;

    public Task SendAuthCodeAsync(string email, string code, CancellationToken ct = default)
    {
        Console.WriteLine();
        Console.WriteLine($"  >>> Лист для {email}: код входу {code} (дійсний 5 хвилин)");
        Console.WriteLine();
        return Task.CompletedTask;
    }
}
