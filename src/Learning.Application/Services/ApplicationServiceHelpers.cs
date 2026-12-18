using FluentValidation;
using Learning.Application.DTOs;
using Learning.Application.Exceptions;
using Learning.Application.Interfaces;
using Learning.Domain.Entities;
using Learning.Domain.ValueObjects;

namespace Learning.Application.Services;

internal static class ApplicationServiceHelpers
{
    public static bool TryParseEnumName<TEnum>(string? value, out TEnum parsed)
        where TEnum : struct, Enum
    {
        parsed = default;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var trimmed = value.Trim();
        var isDefinedName = Enum.GetNames<TEnum>()
            .Any(name => string.Equals(name, trimmed, StringComparison.OrdinalIgnoreCase));

        return isDefinedName && Enum.TryParse(trimmed, ignoreCase: true, out parsed);
    }

    public static async Task ValidateAsync<TRequest>(
        IValidator<TRequest> validator,
        TRequest request,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        if (result.IsValid)
            return;

        var errors = result.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(
                g => string.IsNullOrWhiteSpace(g.Key) ? "request" : g.Key,
                g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

        throw new Exceptions.ValidationException(errors);
    }

    public static async Task EnsureActiveAccountAsync(
        IIdentityServiceClient identityClient,
        CurrentUserActor actor,
        CancellationToken cancellationToken)
    {
        var status = await identityClient.GetUserStatusAsync(actor.UserId, actor.BearerToken, cancellationToken);
        if (!status.IsActive)
        {
            throw new ForbiddenAccessException(
                "Your user account is inactive and cannot perform protected operations (RB-09).",
                "Auth.AccountInactive");
        }
    }

    public static CategoryResponseDto ToDto(this Category category) => new(
        category.Id,
        category.Name,
        category.Slug,
        category.Description,
        category.Icon,
        category.IsActive,
        category.CreatedAt,
        category.UpdatedAt);

    public static ModuleMethodologyDto ToDto(this ModuleMethodologyTemplate template) => new(
        template.LearningObjective,
        template.TheorySummary,
        template.DoubtsGuidance,
        template.SelfExplanationPrompt,
        template.ChallengeStatement,
        template.EvaluationRubric,
        template.FeedbackGuidelines,
        template.AdvancementCriteria,
        template.IsComplete());

    public static ModuleMethodologyTemplate ToDomain(this ModuleMethodologyDto dto) =>
        ModuleMethodologyTemplate.Create(
            dto.LearningObjective,
            dto.TheorySummary,
            dto.DoubtsGuidance,
            dto.SelfExplanationPrompt,
            dto.ChallengeStatement,
            dto.EvaluationRubric,
            dto.FeedbackGuidelines,
            dto.AdvancementCriteria);

    public static LessonSummaryDto ToSummaryDto(this Lesson lesson) => new(
        lesson.Id,
        lesson.ModuleId,
        lesson.Title,
        lesson.LearningObjective,
        lesson.EstimatedMinutes,
        lesson.OrderIndex,
        lesson.Resources.Count);

    public static ResourceResponseDto ToDto(this Resource resource) => new(
        resource.Id,
        resource.LessonId,
        resource.Title,
        resource.Type.ToString(),
        resource.Content,
        resource.Url,
        resource.OrderIndex,
        resource.CreatedAt,
        resource.UpdatedAt);

    public static ModuleDetailDto ToDetailDto(this Module module) => new(
        module.Id,
        module.CourseId,
        module.Title,
        module.Description,
        module.OrderIndex,
        module.Methodology.ToDto(),
        module.CreatedAt,
        module.UpdatedAt,
        module.Lessons
            .OrderBy(l => l.OrderIndex)
            .Select(l => l.ToSummaryDto())
            .ToList());

    public static CourseSummaryDto ToSummaryDto(this Course course) => new(
        course.Id,
        course.CategoryId,
        course.Category?.Name ?? string.Empty,
        course.Category?.Slug ?? string.Empty,
        course.TeacherId,
        course.Title,
        course.Slug,
        course.Description,
        course.Level,
        course.Requirements,
        course.Icon,
        course.AccessTier.ToString(),
        course.Status.ToString(),
        course.IsIndexedInCatalog,
        course.Modules.Count,
        course.Modules.Sum(m => m.Lessons.Count),
        course.PublishedAt,
        course.CreatedAt,
        course.UpdatedAt);

    public static CourseDetailDto ToDetailDto(
        this Course course,
        bool isEnrolled,
        bool hasAccess,
        string? accessDenialReason,
        bool includeFullMethodology) => new(
        course.Id,
        course.CategoryId,
        course.Category?.Name ?? string.Empty,
        course.Category?.Slug ?? string.Empty,
        course.TeacherId,
        course.Title,
        course.Slug,
        course.Description,
        course.Level,
        course.Requirements,
        course.Icon,
        course.AccessTier.ToString(),
        course.Status.ToString(),
        course.IsIndexedInCatalog,
        isEnrolled,
        hasAccess,
        accessDenialReason,
        course.PublishedAt,
        course.PublishedByAdminId,
        course.CreatedAt,
        course.UpdatedAt,
        course.Modules
            .OrderBy(m => m.OrderIndex)
            .Select(m => new ModuleSummaryDto(
                m.Id,
                m.CourseId,
                m.Title,
                m.Description,
                m.OrderIndex,
                m.Methodology.IsComplete(),
                includeFullMethodology ? m.Methodology.ToDto() : null,
                m.Lessons
                    .OrderBy(l => l.OrderIndex)
                    .Select(l => l.ToSummaryDto())
                    .ToList()))
            .ToList());

    public static TutorCourseContextDto ToTutorContextDto(this Course course) => new(
        course.Id,
        course.Title,
        course.Slug,
        course.Description,
        course.Level,
        course.Requirements,
        course.Category?.Name ?? string.Empty,
        course.AccessTier.ToString(),
        course.PublishedAt,
        course.Modules
            .OrderBy(m => m.OrderIndex)
            .Select(m => new TutorModuleContextDto(
                m.Id,
                m.Title,
                m.Description,
                m.OrderIndex,
                m.Methodology.ToDto(),
                m.Lessons
                    .OrderBy(l => l.OrderIndex)
                    .Select(l => new TutorLessonContextDto(
                        l.Id,
                        l.Title,
                        l.LearningObjective,
                        l.TheoryContent,
                        l.CodeExample,
                        l.CodeLanguage,
                        l.EstimatedMinutes,
                        l.OrderIndex,
                        l.Resources
                            .OrderBy(r => r.OrderIndex)
                            .Select(r => r.ToDto())
                            .ToList()))
                    .ToList()))
            .ToList());
}
