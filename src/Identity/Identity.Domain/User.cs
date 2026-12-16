namespace SkillPath.Identity.Domain;

public enum UserRole
{
    Alumno,
    Profesor,
    Administrador
}

public sealed class User
{
    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string NormalizedEmail { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid Version { get; private set; }
    public Guid AccessVersion { get; private set; }

    private User() { }

    public static User Create(string email, string displayName, DateTimeOffset now,
        UserRole role = UserRole.Alumno)
    {
        return new User
        {
            Id = Guid.NewGuid(),
            Email = email.Trim(),
            NormalizedEmail = NormalizeEmail(email),
            DisplayName = displayName.Trim(),
            Role = role,
            IsActive = true,
            CreatedAt = now.ToUniversalTime(),
            UpdatedAt = now.ToUniversalTime(),
            Version = Guid.NewGuid(),
            AccessVersion = Guid.NewGuid()
        };
    }

    public static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    public void SetPasswordHash(string hash)
    {
        if (string.IsNullOrWhiteSpace(hash))
            throw new ArgumentException("El hash es obligatorio.", nameof(hash));
        PasswordHash = hash;
        Version = Guid.NewGuid();
    }

    public void Rename(string displayName, DateTimeOffset now)
    {
        DisplayName = displayName.Trim();
        Touch(now);
    }

    public void ChangeRole(UserRole role, DateTimeOffset now)
    {
        if (Role == role) return;
        Role = role;
        AccessVersion = Guid.NewGuid();
        Touch(now);
    }

    public void ChangeStatus(bool active, DateTimeOffset now)
    {
        if (IsActive == active) return;
        IsActive = active;
        AccessVersion = Guid.NewGuid();
        Touch(now);
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now.ToUniversalTime();
        Version = Guid.NewGuid();
    }
}
