using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TaskManagement.Api.Common;
using TaskManagement.Api.Data;
using TaskManagement.Api.Domain;

namespace TaskManagement.Api.Auth;

public interface IAuthService
{
    Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct);
    Task LogoutAsync(Guid userId, string refreshToken, CancellationToken ct);
}

public sealed class AuthService(
    AppDbContext db,
    IPasswordHasher<User> hasher,
    ITokenService tokens,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider time) : IAuthService
{
    private readonly JwtOptions _jwt = jwtOptions.Value;

    public async Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        ValidatePasswordStrength(request.Password);

        var email = User.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ConflictException("An account with this email already exists.");

        var user = User.Create(request.FullName, email, time.GetUtcNow());
        user.SetPasswordHash(hasher.HashPassword(user, request.Password));
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();

            // If the email now exists we lost a race with a concurrent registration; the unique index protected us.
            if (await db.Users.AnyAsync(u => u.Email == email, ct))
                throw new ConflictException("An account with this email already exists.");

            throw;
        }

        return new UserDto { Id = user.Id, FullName = user.FullName, Email = user.Email, CreatedAtUtc = user.CreatedAtUtc };
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = User.NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);

        if (user is null)
        {
            // Spend comparable time to make user enumeration via timing harder.
            hasher.HashPassword(null!, request.Password);
            throw InvalidCredentials();
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed) throw InvalidCredentials();

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.SetPasswordHash(hasher.HashPassword(user, request.Password));

        return await IssueTokensAsync(user, Guid.NewGuid(), ct);
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored?.User is null) throw new UnauthorizedException("Invalid refresh token.");

        var now = time.GetUtcNow();

        if (stored.RevokedAtUtc is not null)
        {
            // An already-rotated/revoked token is being replayed: assume theft and kill the whole chain.
            await RevokeFamilyAsync(stored.FamilyId, now, ct);
            throw new UnauthorizedException("Invalid refresh token.");
        }

        if (stored.ExpiresAtUtc <= now) throw new UnauthorizedException("Refresh token has expired.");

        var response = await IssueTokensAsync(stored.User, stored.FamilyId, ct, save: false);
        stored.Revoke(now, TokenService.Hash(response.RefreshToken));
        await db.SaveChangesAsync(ct);
        return response;
    }

    public async Task LogoutAsync(Guid userId, string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash && t.UserId == userId, ct);
        if (stored is null) return; // idempotent; never reveal whether a token exists

        await RevokeFamilyAsync(stored.FamilyId, time.GetUtcNow(), ct);
    }

    private async Task<AuthResponse> IssueTokensAsync(User user, Guid familyId, CancellationToken ct, bool save = true)
    {
        var now = time.GetUtcNow();
        var (accessToken, accessExpires) = tokens.CreateAccessToken(user);
        var (refreshToken, refreshHash) = tokens.CreateRefreshToken();
        var refreshExpires = now.AddDays(_jwt.RefreshTokenDays);

        db.RefreshTokens.Add(RefreshToken.Create(user.Id, refreshHash, familyId, now, refreshExpires));
        if (save) await db.SaveChangesAsync(ct);

        return new AuthResponse
        {
            AccessToken = accessToken,
            AccessTokenExpiresAtUtc = accessExpires,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAtUtc = refreshExpires
        };
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken ct)
    {
        var active = await db.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAtUtc == null).ToListAsync(ct);
        foreach (var token in active) token.Revoke(now);
        await db.SaveChangesAsync(ct);
    }

    private static UnauthorizedException InvalidCredentials() => new("Invalid email or password.");

    private static void ValidatePasswordStrength(string password)
    {
        var problems = new List<string>();
        if (!password.Any(char.IsUpper)) problems.Add("Password must contain an uppercase letter.");
        if (!password.Any(char.IsLower)) problems.Add("Password must contain a lowercase letter.");
        if (!password.Any(char.IsDigit)) problems.Add("Password must contain a digit.");

        if (problems.Count > 0)
            throw new DomainValidationException(new Dictionary<string, string[]> { ["Password"] = problems.ToArray() });
    }
}
