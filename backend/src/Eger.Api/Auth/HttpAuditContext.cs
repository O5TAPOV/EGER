using System.Security.Claims;
using Eger.Application.Abstractions;

namespace Eger.Api.Auth;

public class HttpAuditContext : IAuditContext
{
    private readonly IHttpContextAccessor _accessor;

    public HttpAuditContext(IHttpContextAccessor accessor) => _accessor = accessor;

    public string? UserId => _accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

    public bool Suppressed { get; set; }
}
