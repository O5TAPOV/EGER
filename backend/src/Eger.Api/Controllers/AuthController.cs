using Eger.Api.Auth;
using Eger.Application.Dtos;
using Eger.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Eger.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;
    private readonly IConfiguration _configuration;

    public AuthController(AuthService auth, IConfiguration configuration)
    {
        _auth = auth;
        _configuration = configuration;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        return Ok(await _auth.LoginAsync(request, ct));
    }

    [HttpPost("2fa/send")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<LoginResponse>> SendCode([FromBody] Send2FaRequest request, CancellationToken ct)
    {
        return Ok(await _auth.SendCodeAsync(request, ct));
    }

    [HttpPost("verify-2fa")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<LoginResponse>> Verify([FromBody] Verify2FaRequest request, CancellationToken ct)
    {
        return Ok(await _auth.VerifyAsync(request, ct));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var actor = HttpActor.Current(User);
        await _auth.LogoutAsync(actor.UserId, User.FindFirst("jti")?.Value, ct);
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<MeResponse>> Me(CancellationToken ct)
    {
        var actor = HttpActor.Current(User);
        return Ok(await _auth.MeAsync(actor.UserId, ct));
    }

    [Authorize]
    [HttpPost("telegram-link")]
    public async Task<ActionResult<TelegramLinkResponse>> TelegramLink(CancellationToken ct)
    {
        var actor = HttpActor.Current(User);
        var token = await _auth.CreateTelegramLinkTokenAsync(actor.UserId, ct);
        var bot = (_configuration["Telegram:BotUsername"] ?? "").Trim().TrimStart('@');
        if (bot.Length == 0)
            bot = "eger_vspu_bot";
        return Ok(new TelegramLinkResponse
        {
            BotUsername = bot,
            Url = $"https://t.me/{bot}?start={token}"
        });
    }

    [Authorize]
    [HttpPut("2fa")]
    public async Task<ActionResult<MeResponse>> UpdateTwoFactor([FromBody] Update2FaRequest request, CancellationToken ct)
    {
        var actor = HttpActor.Current(User);
        return Ok(await _auth.UpdateTwoFactorAsync(actor.UserId, request, ct));
    }
}
