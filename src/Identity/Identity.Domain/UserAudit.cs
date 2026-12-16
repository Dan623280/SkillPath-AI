namespace SkillPath.Identity.Domain;

public sealed class UserAudit
{
    public Guid Id { get; private set; }
    public Guid ActorUserId { get; private set; }
    public Guid TargetUserId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string OldValue { get; private set; } = string.Empty;
    public string NewValue { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    private UserAudit() { }

    public UserAudit(Guid actor, Guid target, string action, string oldValue, string newValue, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        ActorUserId = actor;
        TargetUserId = target;
        Action = action;
        OldValue = oldValue;
        NewValue = newValue;
        CreatedAt = now.ToUniversalTime();
    }
}
