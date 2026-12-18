using Learning.Domain.Common;
using Learning.Domain.Enums;
using Learning.Domain.Exceptions;
using Learning.Domain.ValueObjects;

namespace Learning.Domain.Entities;

public class Resource : Entity
{
    public const int MaxOrderIndex = 10000;

    public Guid LessonId { get; private set; }
    public Lesson? Lesson { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public ResourceType Type { get; private set; }
    public string? Content { get; private set; }
    public string? Url { get; private set; }
    public int OrderIndex { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    protected Resource()
    {
    }

    private Resource(
        Guid id,
        Guid lessonId,
        string title,
        ResourceType type,
        string? content,
        string? url,
        int orderIndex,
        DateTime nowUtc)
    {
        Id = id;
        LessonId = lessonId;
        Title = title;
        Type = type;
        Content = content;
        Url = url;
        OrderIndex = orderIndex;
        CreatedAt = nowUtc;
        UpdatedAt = nowUtc;
    }

    public static Resource Create(
        Guid lessonId,
        string title,
        ResourceType type,
        string? content,
        string? url,
        int orderIndex,
        DateTime currentUtc,
        Guid? id = null)
    {
        if (lessonId == Guid.Empty)
            throw new InvalidDomainValueException(nameof(LessonId), "Lesson ID is required.");

        var (normalizedTitle, validatedContent, validatedUrl) = ValidateAndNormalize(title, type, content, url, orderIndex);
        var nowUtc = UtcDateTime.Normalize(currentUtc);

        return new Resource(
            id ?? Guid.NewGuid(),
            lessonId,
            normalizedTitle,
            type,
            validatedContent,
            validatedUrl,
            orderIndex,
            nowUtc);
    }

    public void Update(
        string title,
        ResourceType type,
        string? content,
        string? url,
        int orderIndex,
        DateTime currentUtc)
    {
        var (normalizedTitle, validatedContent, validatedUrl) = ValidateAndNormalize(title, type, content, url, orderIndex);

        Title = normalizedTitle;
        Type = type;
        Content = validatedContent;
        Url = validatedUrl;
        OrderIndex = orderIndex;
        UpdatedAt = UtcDateTime.Normalize(currentUtc);
    }

    private static (string Title, string? Content, string? Url) ValidateAndNormalize(
        string title,
        ResourceType type,
        string? content,
        string? url,
        int orderIndex)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidDomainValueException(nameof(Title), "Resource title is required.");

        if (title.Trim().Length > 200)
            throw new InvalidDomainValueException(nameof(Title), "Resource title cannot exceed 200 characters.");

        if (orderIndex <= 0 || orderIndex > MaxOrderIndex)
            throw new InvalidDomainValueException(nameof(OrderIndex), $"Resource order index must be between 1 and {MaxOrderIndex}.");

        string? validatedUrl = null;
        string? validatedContent = string.IsNullOrWhiteSpace(content) ? null : content.Trim();

        if (type == ResourceType.Link)
        {
            validatedUrl = ResourceUrl.Create(url ?? string.Empty).Value;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(validatedContent))
                throw new InvalidDomainValueException(nameof(Content), $"Resource content is required for type '{type}'.");

            if (!string.IsNullOrWhiteSpace(url))
                validatedUrl = ResourceUrl.Create(url).Value;
        }

        return (title.Trim(), validatedContent, validatedUrl);
    }
}
