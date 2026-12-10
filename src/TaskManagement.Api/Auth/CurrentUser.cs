using System.IdentityModel.Tokens.Jwt;
using TaskManagement.Api.Common;

namespace TaskManagement.Api.Auth;

public interface ICurrentUser
{
    /// <summary>The acting user, derived strictly from the verified JWT "sub" claim.</summary>
    Guid UserId { get; }
}

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid UserId
    {
        get
        {
            var value = accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            return Guid.TryParse(value, out var id)
                ? id
                : throw new UnauthorizedException("The authenticated user could not be determined.");
        }
    }
}
