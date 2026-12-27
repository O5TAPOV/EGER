using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using EphemeralMongo;

namespace Eger.Api.Demo;

// Демонстраційний режим для Windows без Docker (EGER_DEMO=true).
// Бекенд сам запускає вбудований MongoDB, тримає сесії й коди в пам'яті,
// роздає зібраний фронтенд і створює демо-дані. Повну версію запускають через Docker.
public static class DemoMode
{
    public const string AdminPassword = "Admin123!";

    private static IMongoRunner? _mongo;
    private static PosixSignalRegistration? _windowClosed;

    public static bool IsEnabled(IConfiguration configuration) => configuration.GetValue<bool>("Demo:Enabled");

    public static void Configure(WebApplicationBuilder builder)
    {
        // Ключ JWT генерується під час кожного запуску: сесії однаково живуть лише в пам'яті.
        if (string.IsNullOrWhiteSpace(builder.Configuration["Jwt:Secret"]))
            builder.Configuration["Jwt:Secret"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        if (string.IsNullOrWhiteSpace(builder.Configuration["Seed:AdminPassword"]))
            builder.Configuration["Seed:AdminPassword"] = AdminPassword;

        // Якщо адресу MongoDB не задано явно, піднімаємо вбудований сервер із тимчасовою базою.
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MONGO_CONNECTION_STRING")))
        {
            Console.WriteLine("Запуск вбудованої бази даних MongoDB…");
            var runner = MongoRunner.Run(new MongoRunnerOptions
            {
                BinaryDirectory = FindMongoBinaries(),
                StandardErrorLogger = line => Console.Error.WriteLine(line),
                ConnectionTimeout = TimeSpan.FromSeconds(60)
            });
            builder.Configuration["Mongo:ConnectionString"] = runner.ConnectionString;
            _mongo = runner;

            // mongod — окремий процес, тож його треба зупинити за будь-якого завершення:
            // Ctrl+C, закриття вікна консолі (на Windows це SIGHUP) чи звичайний вихід.
            AppDomain.CurrentDomain.ProcessExit += (_, _) => StopDatabase();
            _windowClosed = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => StopDatabase());
        }
    }

    // Під час публікації під Windows mongod.exe лежить поруч з Eger.Api.exe,
    // а в інших збірках — у runtimes/<ОС>/native/mongodb/bin. Шукаємо обидва варіанти.
    private static string? FindMongoBinaries()
    {
        var fileName = OperatingSystem.IsWindows() ? "mongod.exe" : "mongod";
        var found = Directory.EnumerateFiles(AppContext.BaseDirectory, fileName, SearchOption.AllDirectories).FirstOrDefault();
        return found is null ? null : Path.GetDirectoryName(found);
    }

    public static void StopDatabase()
    {
        var runner = Interlocked.Exchange(ref _mongo, null);
        try
        {
            runner?.Dispose();
        }
        catch
        {
            // Процес бази міг уже завершитися сам.
        }
    }

    public static void PrintWelcome(string url)
    {
        var lines = new[]
        {
            "",
            "  EGER — демонстраційна версія",
            $"  Адреса: {url}",
            "",
            $"  Адміністратор: admin@eger.ua / {AdminPassword}",
            "  Викладач:      professor@eger.ua / Professor123!",
            "  Студент:       anton.ostapov@eger.ua / Student123!",
            "",
            "  Коди двофакторного входу на пошту з'являються в цьому вікні.",
            "  Дані зберігаються лише до закриття вікна.",
            "  Щоб зупинити систему, закрийте вікно або натисніть Ctrl+C.",
            ""
        };
        Console.WriteLine(string.Join(Environment.NewLine, lines));
    }

    public static void OpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Без графічного середовища (наприклад, на сервері) браузер не відкриється — це не помилка.
        }
    }
}
