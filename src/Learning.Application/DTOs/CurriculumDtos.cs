namespace Learning.Application.DTOs;

public sealed record ModuleMethodologyDto(
    string LearningObjective,
    string TheorySummary,
    string DoubtsGuidance,
    string SelfExplanationPrompt,
    string ChallengeStatement,
    string EvaluationRubric,
    string FeedbackGuidelines,
    string AdvancementCriteria,
    bool IsComplete = false);

public sealed record CreateModuleRequestDto(
    string Title,
    string Description,
    int OrderIndex,
    ModuleMethodologyDto Methodology);

public sealed record UpdateModuleRequestDto(
    string Title,
    string Description,
    int OrderIndex,
    ModuleMethodologyDto Methodology);

public sealed record ModuleSummaryDto(
    Guid Id,
    Guid CourseId,
    string Title,
    string Description,
    int OrderIndex,
    bool IsMethodologyComplete,
    ModuleMethodologyDto? Methodology,
    IReadOnlyList<LessonSummaryDto> Lessons);

public sealed record ModuleDetailDto(
    Guid Id,
    Guid CourseId,
    string Title,
    string Description,
    int OrderIndex,
    ModuleMethodologyDto Methodology,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<LessonSummaryDto> Lessons);

public sealed record CreateLessonRequestDto(
    string Title,
    string LearningObjective,
    string TheoryContent,
    string? CodeExample,
    string? CodeLanguage,
    int EstimatedMinutes,
    int OrderIndex);

public sealed record UpdateLessonRequestDto(
    string Title,
    string LearningObjective,
    string TheoryContent,
    string? CodeExample,
    string? CodeLanguage,
    int EstimatedMinutes,
    int OrderIndex);

public sealed record LessonSummaryDto(
    Guid Id,
    Guid ModuleId,
    string Title,
    string LearningObjective,
    int EstimatedMinutes,
    int OrderIndex,
    int ResourcesCount);

public sealed record CreateResourceRequestDto(
    string Title,
    string Type,
    string? Content,
    string? Url,
    int OrderIndex);

public sealed record UpdateResourceRequestDto(
    string Title,
    string Type,
    string? Content,
    string? Url,
    int OrderIndex);

public sealed record ResourceResponseDto(
    Guid Id,
    Guid LessonId,
    string Title,
    string Type,
    string? Content,
    string? Url,
    int OrderIndex,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record LessonContentResponseDto(
    Guid Id,
    Guid CourseId,
    string CourseTitle,
    string CourseAccessTier,
    Guid ModuleId,
    string ModuleTitle,
    int ModuleOrderIndex,
    ModuleMethodologyDto ModuleMethodology,
    string Title,
    string LearningObjective,
    string TheoryContent,
    string? CodeExample,
    string? CodeLanguage,
    int EstimatedMinutes,
    int OrderIndex,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<ResourceResponseDto> Resources);
