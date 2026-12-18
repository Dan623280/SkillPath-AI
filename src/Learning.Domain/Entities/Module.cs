using Learning.Domain.Common;
using Learning.Domain.Exceptions;
using Learning.Domain.ValueObjects;

namespace Learning.Domain.Entities;

public class Module : Entity
{
    public const int MaxOrderIndex = 10000;

    public Guid CourseId { get; private set; }
    public Course? Course { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public int OrderIndex { get; private set; }
    public ModuleMethodologyTemplate Methodology { get; private set; } = ModuleMethodologyTemplate.Create(null, null, null, null, null, null, null, null);
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private readonly List<Lesson> _lessons = [];
    public IReadOnlyCollection<Lesson> Lessons => _lessons.AsReadOnly();

    protected Module()
    {
    }

    private Module(
        Guid id,
        Guid courseId,
        string title,
        string description,
        int orderIndex,
        ModuleMethodologyTemplate methodology,
        DateTime nowUtc)
    {
        Id = id;
        CourseId = courseId;
        Title = title;
        Description = description;
        OrderIndex = orderIndex;
        Methodology = methodology;
        CreatedAt = nowUtc;
        UpdatedAt = nowUtc;
    }

    public static Module Create(
        Guid courseId,
        string title,
        string description,
        int orderIndex,
        ModuleMethodologyTemplate methodology,
        DateTime currentUtc,
        Guid? id = null)
    {
        if (courseId == Guid.Empty)
            throw new InvalidDomainValueException(nameof(CourseId), "Course ID is required.");

        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidDomainValueException(nameof(Title), "Module title is required.");

        if (title.Trim().Length > 200)
            throw new InvalidDomainValueException(nameof(Title), "Module title cannot exceed 200 characters.");

        if (string.IsNullOrWhiteSpace(description))
            throw new InvalidDomainValueException(nameof(Description), "Module description is required.");

        if (orderIndex <= 0 || orderIndex > MaxOrderIndex)
            throw new InvalidDomainValueException(nameof(OrderIndex), $"Module order index must be between 1 and {MaxOrderIndex}.");

        var nowUtc = UtcDateTime.Normalize(currentUtc);

        return new Module(
            id ?? Guid.NewGuid(),
            courseId,
            title.Trim(),
            description.Trim(),
            orderIndex,
            methodology ?? throw new InvalidDomainValueException(nameof(Methodology), "Methodology template is required."),
            nowUtc);
    }

    public void Update(
        string title,
        string description,
        int orderIndex,
        ModuleMethodologyTemplate methodology,
        DateTime currentUtc)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidDomainValueException(nameof(Title), "Module title is required.");

        if (title.Trim().Length > 200)
            throw new InvalidDomainValueException(nameof(Title), "Module title cannot exceed 200 characters.");

        if (string.IsNullOrWhiteSpace(description))
            throw new InvalidDomainValueException(nameof(Description), "Module description is required.");

        if (orderIndex <= 0 || orderIndex > MaxOrderIndex)
            throw new InvalidDomainValueException(nameof(OrderIndex), $"Module order index must be between 1 and {MaxOrderIndex}.");

        Title = title.Trim();
        Description = description.Trim();
        OrderIndex = orderIndex;
        Methodology = methodology ?? throw new InvalidDomainValueException(nameof(Methodology), "Methodology template is required.");
        UpdatedAt = UtcDateTime.Normalize(currentUtc);
    }

    public void AddLesson(Lesson lesson)
    {
        if (lesson.ModuleId != Id)
            throw new InvalidDomainValueException(nameof(Lesson.ModuleId), "Lesson does not belong to this module.");

        if (_lessons.Any(l => l.OrderIndex == lesson.OrderIndex))
            throw new DuplicateOrderException(nameof(Lesson), lesson.OrderIndex);

        _lessons.Add(lesson);
    }
}
