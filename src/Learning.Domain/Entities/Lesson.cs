using Learning.Domain.Common;
using Learning.Domain.Exceptions;

namespace Learning.Domain.Entities;

public class Lesson : Entity
{
    public const int MaxOrderIndex = 10000;

    public Guid ModuleId { get; private set; }
    public Module? Module { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string LearningObjective { get; private set; } = string.Empty;
    public string TheoryContent { get; private set; } = string.Empty;
    public string? CodeExample { get; private set; }
    public string? CodeLanguage { get; private set; }
    public int EstimatedMinutes { get; private set; }
    public int OrderIndex { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private readonly List<Resource> _resources = [];
    public IReadOnlyCollection<Resource> Resources => _resources.AsReadOnly();

    protected Lesson()
    {
    }

    private Lesson(
        Guid id,
        Guid moduleId,
        string title,
        string learningObjective,
        string theoryContent,
        string? codeExample,
        string? codeLanguage,
        int estimatedMinutes,
        int orderIndex,
        DateTime nowUtc)
    {
        Id = id;
        ModuleId = moduleId;
        Title = title;
        LearningObjective = learningObjective;
        TheoryContent = theoryContent;
        CodeExample = codeExample;
        CodeLanguage = codeLanguage;
        EstimatedMinutes = estimatedMinutes;
        OrderIndex = orderIndex;
        CreatedAt = nowUtc;
        UpdatedAt = nowUtc;
    }

    public static Lesson Create(
        Guid moduleId,
        string title,
        string learningObjective,
        string theoryContent,
        string? codeExample,
        string? codeLanguage,
        int estimatedMinutes,
        int orderIndex,
        DateTime currentUtc,
        Guid? id = null)
    {
        if (moduleId == Guid.Empty)
            throw new InvalidDomainValueException(nameof(ModuleId), "Module ID is required.");

        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidDomainValueException(nameof(Title), "Lesson title is required.");

        if (title.Trim().Length > 200)
            throw new InvalidDomainValueException(nameof(Title), "Lesson title cannot exceed 200 characters.");

        if (string.IsNullOrWhiteSpace(learningObjective))
            throw new InvalidDomainValueException(nameof(LearningObjective), "Lesson learning objective is required.");

        if (string.IsNullOrWhiteSpace(theoryContent))
            throw new InvalidDomainValueException(nameof(TheoryContent), "Lesson theory content is required.");

        if (estimatedMinutes <= 0 || estimatedMinutes > 600)
            throw new InvalidDomainValueException(nameof(EstimatedMinutes), "Estimated minutes must be between 1 and 600.");

        if (orderIndex <= 0 || orderIndex > MaxOrderIndex)
            throw new InvalidDomainValueException(nameof(OrderIndex), $"Lesson order index must be between 1 and {MaxOrderIndex}.");

        var nowUtc = UtcDateTime.Normalize(currentUtc);

        return new Lesson(
            id ?? Guid.NewGuid(),
            moduleId,
            title.Trim(),
            learningObjective.Trim(),
            theoryContent.Trim(),
            string.IsNullOrWhiteSpace(codeExample) ? null : codeExample.Trim(),
            string.IsNullOrWhiteSpace(codeLanguage) ? null : codeLanguage.Trim().ToLowerInvariant(),
            estimatedMinutes,
            orderIndex,
            nowUtc);
    }

    public void Update(
        string title,
        string learningObjective,
        string theoryContent,
        string? codeExample,
        string? codeLanguage,
        int estimatedMinutes,
        int orderIndex,
        DateTime currentUtc)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidDomainValueException(nameof(Title), "Lesson title is required.");

        if (title.Trim().Length > 200)
            throw new InvalidDomainValueException(nameof(Title), "Lesson title cannot exceed 200 characters.");

        if (string.IsNullOrWhiteSpace(learningObjective))
            throw new InvalidDomainValueException(nameof(LearningObjective), "Lesson learning objective is required.");

        if (string.IsNullOrWhiteSpace(theoryContent))
            throw new InvalidDomainValueException(nameof(TheoryContent), "Lesson theory content is required.");

        if (estimatedMinutes <= 0 || estimatedMinutes > 600)
            throw new InvalidDomainValueException(nameof(EstimatedMinutes), "Estimated minutes must be between 1 and 600.");

        if (orderIndex <= 0 || orderIndex > MaxOrderIndex)
            throw new InvalidDomainValueException(nameof(OrderIndex), $"Lesson order index must be between 1 and {MaxOrderIndex}.");

        Title = title.Trim();
        LearningObjective = learningObjective.Trim();
        TheoryContent = theoryContent.Trim();
        CodeExample = string.IsNullOrWhiteSpace(codeExample) ? null : codeExample.Trim();
        CodeLanguage = string.IsNullOrWhiteSpace(codeLanguage) ? null : codeLanguage.Trim().ToLowerInvariant();
        EstimatedMinutes = estimatedMinutes;
        OrderIndex = orderIndex;
        UpdatedAt = UtcDateTime.Normalize(currentUtc);
    }

    public void AddResource(Resource resource)
    {
        if (resource.LessonId != Id)
            throw new InvalidDomainValueException(nameof(Resource.LessonId), "Resource does not belong to this lesson.");

        if (_resources.Any(r => r.OrderIndex == resource.OrderIndex))
            throw new DuplicateOrderException(nameof(Resource), resource.OrderIndex);

        _resources.Add(resource);
    }
}
