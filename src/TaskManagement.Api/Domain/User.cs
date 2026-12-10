namespace TaskManagement.Api.Domain;

public sealed class User
{
    public const int FullNameMaxLength = 150;
    public const int EmailMaxLength = 256;

    private User() { }

    public Guid Id { get; private set; }
    public string FullName { get; private set; } = string.Empty;

    /// <summary>Stored normalized (trimmed, lower-case). Unique index.</summary>
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public ICollection<TaskItem> Tasks { get; } = new List<TaskItem>();
    public ICollection<RefreshToken> RefreshTokens { get; } = new List<RefreshToken>();

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public static User Create(string fullName, string email, DateTimeOffset nowUtc) => new()
    {
        Id = Guid.NewGuid(),
        FullName = fullName.Trim(),
        Email = NormalizeEmail(email),
        CreatedAtUtc = nowUtc.ToUniversalTime()
    };

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;
}
