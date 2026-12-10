namespace TaskManagement.Api.Domain;

/// <summary>
/// A refresh token. Only the SHA-256 hash of the token is stored. Tokens rotate on every refresh and
/// belong to a "family" so that reuse of an already-rotated token can revoke the whole chain.
/// </summary>
public sealed class RefreshToken
{
    private RefreshToken() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public Guid FamilyId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }

    public User? User { get; private set; }

    public static RefreshToken Create(Guid userId, string tokenHash, Guid familyId, DateTimeOffset nowUtc, DateTimeOffset expiresAtUtc) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        TokenHash = tokenHash,
        FamilyId = familyId,
        CreatedAtUtc = nowUtc.ToUniversalTime(),
        ExpiresAtUtc = expiresAtUtc.ToUniversalTime()
    };

    public bool IsActive(DateTimeOffset nowUtc) => RevokedAtUtc is null && ExpiresAtUtc > nowUtc;

    public void Revoke(DateTimeOffset nowUtc, string? replacedByTokenHash = null)
    {
        if (RevokedAtUtc is not null) return;
        RevokedAtUtc = nowUtc.ToUniversalTime();
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
