namespace ComplaintsAPI.Infrastructure.LocalIdentity;

public sealed class LocalAccount
{
    private LocalAccount() { }

    public LocalAccount(Guid id, string email, string normalizedEmail, string role)
    {
        Id = id;
        Email = email;
        NormalizedEmail = normalizedEmail;
        Role = role;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string NormalizedEmail { get; private set; } = string.Empty;
    public string Role { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;
}
