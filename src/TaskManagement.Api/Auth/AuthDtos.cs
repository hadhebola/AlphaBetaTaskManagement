using System.ComponentModel.DataAnnotations;
using TaskManagement.Api.Domain;

namespace TaskManagement.Api.Auth;

public sealed class RegisterRequest
{
    [Required, MaxLength(User.FullNameMaxLength)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(User.EmailMaxLength)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), MaxLength(128)]
    public string Password { get; set; } = string.Empty;
}

public sealed class LoginRequest
{
    [Required, EmailAddress, MaxLength(User.EmailMaxLength)]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(128)]
    public string Password { get; set; } = string.Empty;
}

public sealed class RefreshTokenRequest
{
    [Required, MaxLength(512)]
    public string RefreshToken { get; set; } = string.Empty;
}

public sealed class UserDto
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; init; }
}

public sealed class AuthResponse
{
    public string TokenType { get; init; } = "Bearer";
    public string AccessToken { get; init; } = string.Empty;
    public DateTimeOffset AccessTokenExpiresAtUtc { get; init; }
    public string RefreshToken { get; init; } = string.Empty;
    public DateTimeOffset RefreshTokenExpiresAtUtc { get; init; }
}
