using Learning.Domain.Common;
using Learning.Domain.Errors;
using Learning.Domain.Exceptions;
using Learning.Domain.ValueObjects;

namespace Learning.Domain.Entities;

public class Category : AggregateRoot
{
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string? Icon { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private readonly List<Course> _courses = [];
    public IReadOnlyCollection<Course> Courses => _courses.AsReadOnly();

    protected Category()
    {
    }

    private Category(
        Guid id,
        string name,
        string slug,
        string description,
        string? icon,
        DateTime nowUtc)
    {
        Id = id;
        Name = name;
        Slug = slug;
        Description = description;
        Icon = icon;
        IsActive = true;
        CreatedAt = nowUtc;
        UpdatedAt = nowUtc;
    }

    public static Category Create(
        string name,
        string? slug,
        string description,
        string? icon,
        DateTime currentUtc,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidDomainValueException(nameof(Name), "Category name is required.");

        if (name.Trim().Length > 120)
            throw new InvalidDomainValueException(nameof(Name), "Category name cannot exceed 120 characters.");

        if (string.IsNullOrWhiteSpace(description))
            throw new InvalidDomainValueException(nameof(Description), "Category description is required.");

        var normalizedSlug = ValueObjects.Slug.Create(string.IsNullOrWhiteSpace(slug) ? name : slug, nameof(Slug)).Value;
        var nowUtc = UtcDateTime.Normalize(currentUtc);

        return new Category(
            id ?? Guid.NewGuid(),
            name.Trim(),
            normalizedSlug,
            description.Trim(),
            string.IsNullOrWhiteSpace(icon) ? null : icon.Trim(),
            nowUtc);
    }

    public void Update(string name, string? slug, string description, string? icon, bool isActive, DateTime currentUtc)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidDomainValueException(nameof(Name), "Category name is required.");

        if (name.Trim().Length > 120)
            throw new InvalidDomainValueException(nameof(Name), "Category name cannot exceed 120 characters.");

        if (string.IsNullOrWhiteSpace(description))
            throw new InvalidDomainValueException(nameof(Description), "Category description is required.");

        Name = name.Trim();
        Slug = ValueObjects.Slug.Create(string.IsNullOrWhiteSpace(slug) ? name : slug, nameof(Slug)).Value;
        Description = description.Trim();
        Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
        IsActive = isActive;
        UpdatedAt = UtcDateTime.Normalize(currentUtc);
    }

    public void Deactivate(DateTime currentUtc)
    {
        if (!IsActive)
            throw new BusinessRuleException(DomainErrors.Category.AlreadyInactive);

        IsActive = false;
        UpdatedAt = UtcDateTime.Normalize(currentUtc);
    }
}
