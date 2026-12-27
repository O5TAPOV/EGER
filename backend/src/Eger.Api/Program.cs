using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Eger.Api.Auth;
using Eger.Api.Demo;
using Eger.Api.Middleware;
using Eger.Api.Security;
using Eger.Application;
using Eger.Application.Abstractions;
using Eger.Application.Services;
using Eger.Infrastructure;
using Eger.Infrastructure.Mongo;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using MongoDB.Bson;
using StackExchange.Redis;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

static void BindEnv(WebApplicationBuilder webBuilder, string envName, string configKey)
{
    var value = Environment.GetEnvironmentVariable(envName);
    if (!string.IsNullOrWhiteSpace(value))
        webBuilder.Configuration[configKey] = value;
}

var builder = WebApplication.CreateBuilder(args);

BindEnv(builder, "MONGO_CONNECTION_STRING", "Mongo:ConnectionString");
BindEnv(builder, "MONGO_DATABASE", "Mongo:Database");
BindEnv(builder, "REDIS_CONNECTION_STRING", "Redis:ConnectionString");
BindEnv(builder, "JWT_SECRET", "Jwt:Secret");
BindEnv(builder, "JWT_ISSUER", "Jwt:Issuer");
BindEnv(builder, "JWT_AUDIENCE", "Jwt:Audience");
BindEnv(builder, "TELEGRAM_BOT_TOKEN", "Telegram:BotToken");
BindEnv(builder, "TELEGRAM_BOT_USERNAME", "Telegram:BotUsername");
BindEnv(builder, "SMTP_HOST", "Smtp:Host");
BindEnv(builder, "SMTP_PORT", "Smtp:Port");
BindEnv(builder, "SMTP_USER", "Smtp:User");
BindEnv(builder, "SMTP_PASSWORD", "Smtp:Password");
BindEnv(builder, "SMTP_FROM", "Smtp:From");
BindEnv(builder, "BREVO_API_KEY", "Brevo:ApiKey");
BindEnv(builder, "BREVO_FROM", "Brevo:From");
BindEnv(builder, "CORS_ORIGINS", "Cors:Origins");
BindEnv(builder, "SEED_ADMIN_EMAIL", "Seed:AdminEmail");
BindEnv(builder, "SEED_ADMIN_PASSWORD", "Seed:AdminPassword");
BindEnv(builder, "SWAGGER_ENABLED", "Swagger:Enabled");
BindEnv(builder, "FORWARD_LIMIT", "ForwardedHeaders:ForwardLimit");
BindEnv(builder, "EGER_DEMO", "Demo:Enabled");

var demo = DemoMode.IsEnabled(builder.Configuration);
if (demo)
{
    DemoMode.Configure(builder);
    // У демо в консолі лишаються тільки попередження й помилки, а також коди входу.
    builder.Configuration["Logging:LogLevel:Default"] = "Warning";
    builder.Configuration["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning";
    builder.Configuration["Logging:LogLevel:Microsoft.AspNetCore.DataProtection"] = "Error";
    if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]))
        builder.WebHost.UseUrls("http://localhost:5080");
}

var jwtSecret = builder.Configuration["Jwt:Secret"] ?? "";
if (Encoding.UTF8.GetByteCount(jwtSecret) < 32)
    throw new InvalidOperationException("Jwt:Secret має містити щонайменше 32 байти. Задайте JWT_SECRET.");
// Ключ із прикладів і appsettings.Development.json відомий усім, тож поза розробкою він заборонений.
if (!builder.Environment.IsDevelopment() && jwtSecret == "eger-dev-only-change-me-please-32b!")
    throw new InvalidOperationException("JWT_SECRET має демонстраційне значення. Згенеруйте власний ключ: openssl rand -base64 48");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuditContext, HttpAuditContext>();

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .SelectMany(entry => entry.Value!.Errors)
                .Select(error =>
                {
                    var message = error.ErrorMessage;
                    if (string.IsNullOrWhiteSpace(message) || message.Contains("request body", StringComparison.OrdinalIgnoreCase))
                        return "Перевірте заповнені поля";
                    return message;
                })
                .Distinct()
                .ToArray();
            return new BadRequestObjectResult(new { message = errors.Length == 0 ? "Некоректні дані" : string.Join(" ", errors) });
        };
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "EGER API",
        Version = "v1",
        Description = "Electronic Grading and Educational Records — інформаційна система «Деканат»"
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "JWT у форматі: Bearer {token}",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var origins = (builder.Configuration["Cors:Origins"] ?? "http://localhost:5173,http://localhost:8080")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
        policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod());
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.Name,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userId = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(jti))
                {
                    context.Fail("Недійсний токен");
                    return;
                }

                var sessions = context.HttpContext.RequestServices.GetRequiredService<ISessionStore>();
                if (!await sessions.IsActiveAsync(userId, jti, context.HttpContext.RequestAborted))
                    context.Fail("Сесію завершено");
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { message = "Потрібна авторизація" }));
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { message = "Недостатньо прав" }));
            }
        };
    });

builder.Services.AddAuthorization();

// API стоїть за nginx, тому справжня IP-адреса клієнта приходить у X-Forwarded-For.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
    // Скільки проксі стоїть перед бекендом: 1 — лише nginx фронтенду,
    // 2 — ще й Caddy на сервері (docker-compose.prod.yml). Від цього залежить,
    // чию адресу бачить обмеження частоти входів.
    options.ForwardLimit = builder.Configuration.GetValue("ForwardedHeaders:ForwardLimit", 1);
});

// Не більше 10 спроб входу або перевірки коду за хвилину з однієї адреси.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            JsonSerializer.Serialize(new { message = "Забагато спроб. Зачекайте хвилину і спробуйте ще раз." }),
            token);
    };
    options.AddPolicy("auth", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await services.GetRequiredService<IUserRepository>().EnsureIndexesAsync();
    await services.GetRequiredService<IStudentRepository>().EnsureIndexesAsync();
    await services.GetRequiredService<IProfessorRepository>().EnsureIndexesAsync();
    await services.GetRequiredService<ISubjectRepository>().EnsureIndexesAsync();
    await services.GetRequiredService<IGradeRepository>().EnsureIndexesAsync();
    await services.GetRequiredService<IClassSessionRepository>().EnsureIndexesAsync();
    await services.GetRequiredService<IJournalSheetRepository>().EnsureIndexesAsync();
    await services.GetRequiredService<IGradeAuditRepository>().EnsureIndexesAsync();
    await services.GetRequiredService<IGradingSettingsRepository>().GetAsync();
    await services.GetRequiredService<OrphanGradeLinker>().LinkAllAsync();

    var adminEmail = app.Configuration["Seed:AdminEmail"] ?? "admin@eger.ua";
    var adminPassword = app.Configuration["Seed:AdminPassword"] ?? "";
    if (string.IsNullOrWhiteSpace(adminPassword))
        throw new InvalidOperationException("Задайте SEED_ADMIN_PASSWORD: пароль початкового адміністратора.");
    await services.GetRequiredService<AdminBootstrap>().EnsureAdminAsync(adminEmail, adminPassword);
    app.Logger.LogInformation("EgerDb готова. Початковий адміністратор: {Email}", adminEmail);

    // Демо-база щоразу нова, тож одразу заповнюємо її групами, дисциплінами й оцінками.
    if (demo)
        await services.GetRequiredService<SeedService>().GenerateAsync();
}

app.UseForwardedHeaders();
if (demo)
{
    // У демо бекенд сам роздає зібраний фронтенд (папка wwwroot), без nginx.
    app.UseDefaultFiles();
    app.UseStaticFiles();
}
app.UseMiddleware<ExceptionMiddleware>();
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "EGER API v1");
        options.RoutePrefix = "swagger";
    });
}
app.UseRouting();
app.UseRateLimiter();
app.UseCors("frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", async (MongoContext mongo, IServiceProvider provider) =>
{
    await mongo.Database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));
    // У демо Redis немає: сесії зберігаються в пам'яті.
    var redis = provider.GetService<IConnectionMultiplexer>();
    if (redis is null)
        return Results.Ok(new { status = "ok", mode = "demo" });
    var pong = await redis.GetDatabase().PingAsync();
    return Results.Ok(new { status = "ok", redisMs = Math.Round(pong.TotalMilliseconds, 1) });
});

if (demo)
{
    // Адреси на кшталт /student чи /admin обробляє React Router, тож віддаємо index.html.
    app.MapFallbackToFile("index.html");
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var url = (app.Urls.FirstOrDefault() ?? "http://localhost:5080")
            .Replace("://+", "://localhost").Replace("://*", "://localhost").Replace("://0.0.0.0", "://localhost");
        DemoMode.PrintWelcome(url);
        if (app.Configuration.GetValue("Demo:OpenBrowser", true))
            DemoMode.OpenBrowser(url);
    });
}

app.Run();

// Після зупинки вебсервера гасимо й вбудовану базу демо-режиму.
DemoMode.StopDatabase();
