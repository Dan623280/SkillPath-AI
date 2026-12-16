using SkillPath.Identity.Domain;

namespace SkillPath.Identity.Application;

public sealed record RegisterRequest(string? Email, string? Password, string? DisplayName);
public sealed record LoginRequest(string? Email, string? Password);
public sealed record UpdateProfileRequest(string? DisplayName);
public sealed record ChangeRoleRequest(string? Role);
public sealed record ChangeStatusRequest(bool? IsActive);

public sealed record UserResponse(Guid UserId, string Email, string DisplayName, string Role,
    bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    public static UserResponse From(User u) => new(u.Id, u.Email, u.DisplayName, u.Role.ToString(),
        u.IsActive, u.CreatedAt, u.UpdatedAt);
}

public sealed record AccessTokenResponse(string AccessToken, string TokenType, int ExpiresIn,
    Guid UserId, string Role);
public sealed record StatusResponse(Guid UserId, bool IsActive, string Role);
public sealed record UserPage(IReadOnlyList<UserResponse> Items, int Page, int PageSize, int Total);
public sealed record UserFilter(string? Search, UserRole? Role, bool? IsActive, int Page, int PageSize);

public interface IUserStore
{
    Task<User?> FindByIdAsync(Guid id, CancellationToken ct);
    Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken ct);
    Task<(IReadOnlyList<User> Items, int Total)> ListAsync(UserFilter filter, CancellationToken ct);
    Task<int> CountActiveAdminsAsync(CancellationToken ct);
    void Add(User user);
    void AddAudit(UserAudit audit);
    Task SaveAsync(CancellationToken ct);
    Task<T> RunSerializableAsync<T>(Func<Task<T>> action, CancellationToken ct);
}

public interface IPasswordService
{
    string Hash(User user, string password);
    PasswordCheck Verify(User? user, string password);
}
public enum PasswordCheck { Failed, Valid, NeedsRehash }

public interface IAccessTokenIssuer
{
    AccessTokenResponse Issue(User user);
}

public sealed class IdentityException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
