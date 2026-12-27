using Eger.Application.Abstractions;
using Eger.Infrastructure.Mail;
using Eger.Infrastructure.Memory;
using Eger.Infrastructure.Mongo;
using Eger.Infrastructure.Redis;
using Eger.Infrastructure.Security;
using Eger.Infrastructure.Telegram;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Eger.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<MongoContext>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<IProfessorRepository, ProfessorRepository>();
        services.AddScoped<ISubjectRepository, SubjectRepository>();
        services.AddScoped<GradeRepository>();
        services.AddScoped<IGradeAuditRepository, GradeAuditRepository>();
        services.AddScoped<IGradeRepository>(provider => new AuditingGradeRepository(
            provider.GetRequiredService<GradeRepository>(),
            provider.GetRequiredService<IGradeAuditRepository>(),
            provider.GetService<IAuditContext>() ?? new NoAuditContext()));
        services.AddScoped<IClassSessionRepository, ClassSessionRepository>();
        services.AddScoped<IJournalSheetRepository, JournalSheetRepository>();
        services.AddScoped<IGradingSettingsRepository, GradingSettingsRepository>();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ITelegramNotifier, TelegramNotifier>();

        if (configuration.GetValue<bool>("Demo:Enabled"))
        {
            // Демо для Windows без Docker: Redis не потрібен, а коди 2FA з'являються в консолі.
            services.AddSingleton<MemoryKeyValueStore>();
            services.AddSingleton<ISessionStore, MemorySessionStore>();
            services.AddSingleton<IEmailSender, ConsoleEmailSender>();
            services.AddSingleton<ITwoFactorService, MemoryTwoFactorService>();
            services.AddSingleton<ILoginChallengeStore, MemoryLoginChallengeStore>();
            services.AddSingleton<ITelegramLinkStore, MemoryTelegramLinkStore>();
        }
        else
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
            {
                var connection = configuration["Redis:ConnectionString"];
                if (string.IsNullOrWhiteSpace(connection))
                    connection = "localhost:6379,abortConnect=false";
                if (!connection.Contains("abortConnect", StringComparison.OrdinalIgnoreCase))
                    connection += ",abortConnect=false";
                return ConnectionMultiplexer.Connect(connection);
            });
            services.AddSingleton<ISessionStore, RedisSessionStore>();
            // Якщо задано BREVO_API_KEY, пошта йде через HTTPS API Brevo, інакше через SMTP.
            services.AddSingleton<SmtpEmailSender>();
            services.AddSingleton<BrevoEmailSender>();
            services.AddSingleton<IEmailSender>(provider =>
            {
                var brevo = provider.GetRequiredService<BrevoEmailSender>();
                return brevo.IsConfigured ? brevo : provider.GetRequiredService<SmtpEmailSender>();
            });
            services.AddSingleton<ITwoFactorService, RedisTwoFactorService>();
            services.AddSingleton<ILoginChallengeStore, RedisLoginChallengeStore>();
            services.AddSingleton<ITelegramLinkStore, RedisTelegramLinkStore>();
        }

        services.AddHostedService<TelegramLinkHostedService>();
        return services;
    }
}
