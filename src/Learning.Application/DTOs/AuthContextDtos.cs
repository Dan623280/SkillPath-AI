using Learning.Domain.Enums;

namespace Learning.Application.DTOs;

public sealed record CurrentUserActor(Guid UserId, string Role, string? BearerToken)
{
    public bool IsAdmin => string.Equals(Role, RoleNames.Admin, StringComparison.Ordinal);
    public bool IsTeacher => string.Equals(Role, RoleNames.Teacher, StringComparison.Ordinal);
    public bool IsStudent => string.Equals(Role, RoleNames.Student, StringComparison.Ordinal);
}

public sealed record UserStatusDto(Guid UserId, bool IsActive, string? Role = null);

public sealed record SubscriptionAccessDto(Guid UserId, string Plan, bool HasPremium);
