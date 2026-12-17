using System.Text.Json.Serialization;
using Assessment.Domain.Enums;

namespace Assessment.Application.Dtos;

// ---------- Evaluaciones (HU-17) ----------

public sealed record CreateEvaluationRequest(
    Guid CourseId,
    Guid? ModuleId,
    Guid? LessonId,
    string Title,
    string? Description,
    string? Topic,
    decimal PassingScore,
    int MaxAttempts);

public sealed record CreateOptionRequest(string Text, bool IsCorrect);

public sealed record CreateQuestionRequest(
    string Text,
    string? Topic,
    decimal Points,
    List<CreateOptionRequest> Options);

public sealed record UpdateEvaluationStatusRequest(EvaluationStatus Status);

/// <summary><c>IsCorrect</c> solo se serializa para Profesor/Administrador (nulo => omitido).</summary>
public sealed record OptionDto(
    Guid Id,
    string Text,
    int Order,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? IsCorrect);

public sealed record QuestionDto(Guid Id, string Text, string? Topic, decimal Points, int Order, List<OptionDto> Options);

public sealed record EvaluationDto(
    Guid Id,
    Guid CourseId,
    Guid? ModuleId,
    Guid? LessonId,
    string Title,
    string? Description,
    string? Topic,
    decimal PassingScore,
    int MaxAttempts,
    EvaluationStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    List<QuestionDto> Questions);

// ---------- Intentos y resultados (HU-18, HU-19) ----------

public sealed record AnswerRequest(Guid QuestionId, List<Guid> SelectedOptionIds);

public sealed record SubmitAttemptRequest(List<AnswerRequest> Answers);

public sealed record AttemptAnswerDto(
    Guid QuestionId,
    string QuestionText,
    string? Topic,
    List<Guid> SelectedOptionIds,
    bool IsCorrect,
    decimal PointsAwarded);

public sealed record AttemptSummaryDto(
    Guid Id,
    Guid EvaluationId,
    int AttemptNumber,
    AttemptStatus Status,
    DateTime StartedAt,
    DateTime? SubmittedAt,
    decimal? Score,
    bool? Passed);

/// <summary>
/// Detalle de intento. Al iniciar contiene <c>Questions</c> (sin IsCorrect);
/// una vez enviado contiene resultados, <c>TopicsToReinforce</c> y <c>Answers</c>.
/// </summary>
public sealed record AttemptDto(
    Guid Id,
    Guid EvaluationId,
    int AttemptNumber,
    AttemptStatus Status,
    DateTime StartedAt,
    DateTime? SubmittedAt,
    decimal? Score,
    decimal? EarnedPoints,
    decimal? TotalPoints,
    bool? Passed,
    decimal PassingScore,
    List<string> TopicsToReinforce,
    int MaxAttempts,
    int AttemptsRemaining,
    bool CanRetry,
    List<QuestionDto>? Questions,
    List<AttemptAnswerDto>? Answers);

// ---------- Retos (HU-20) ----------

public sealed record CriterionRequest(string Name, string? Description, decimal MaxPoints);

public sealed record CreateChallengeRequest(
    Guid CourseId,
    Guid? ModuleId,
    Guid? LessonId,
    string Title,
    string? Description,
    string Instructions,
    List<string>? Objectives,
    List<CriterionRequest> EvaluationCriteria,
    decimal PassingScore,
    ChallengeStatus? Status);

public sealed record CriterionDto(string Name, string? Description, decimal MaxPoints);

public sealed record ChallengeDto(
    Guid Id,
    Guid CourseId,
    Guid? ModuleId,
    Guid? LessonId,
    string Title,
    string? Description,
    string Instructions,
    List<string> Objectives,
    List<CriterionDto> EvaluationCriteria,
    decimal PassingScore,
    ChallengeStatus Status,
    DateTime CreatedAt);

public sealed record CreateSubmissionRequest(string? Content, string? Url);

public sealed record CriterionScoreDto(string Name, decimal Points);

public sealed record EvaluateSubmissionRequest(List<CriterionScoreDto> Scores, string? Comment);

public sealed record SubmissionDto(
    Guid Id,
    Guid ChallengeId,
    Guid UserId,
    string? Content,
    string? Url,
    SubmissionStatus Status,
    DateTime SubmittedAt,
    decimal? Score,
    bool? Passed,
    List<CriterionScoreDto> CriteriaScores,
    string? EvaluatorComment,
    DateTime? EvaluatedAt);

// ---------- Comprensión y retroalimentación ----------

public sealed record CreateUnderstandingCheckRequest(Guid CourseId, Guid? ModuleId, Guid? LessonId, string Prompt);

public sealed record UnderstandingCheckDto(
    Guid Id, Guid CourseId, Guid? ModuleId, Guid? LessonId, string Prompt, DateTime CreatedAt);

public sealed record CreateUnderstandingResponseRequest(string ResponseText, int? Confidence);

public sealed record UnderstandingResponseDto(
    Guid Id, Guid UnderstandingCheckId, string ResponseText, int? Confidence, DateTime SubmittedAt);

/// <summary>
/// Debe indicarse exactamente un destino: <c>AttemptId</c>, <c>SubmissionId</c> o
/// <c>UnderstandingCheckId</c> + <c>UnderstandingCheckResponseId</c>.
/// </summary>
public sealed record CreateFeedbackRequest(
    Guid? AttemptId,
    Guid? SubmissionId,
    Guid? UnderstandingCheckId,
    Guid? UnderstandingCheckResponseId,
    List<string>? Strengths,
    List<string>? Improvements,
    List<string>? NextSteps);

public sealed record FeedbackDto(
    Guid Id,
    Guid? AttemptId,
    Guid? SubmissionId,
    Guid? UnderstandingCheckId,
    Guid? UnderstandingCheckResponseId,
    List<string> Strengths,
    List<string> Improvements,
    List<string> NextSteps,
    DateTime CreatedAt);

// ---------- Progreso (HU-21) ----------

/// <summary>Cuerpo opcional: solo necesario si Learning no devuelve el courseId de la lección.</summary>
public sealed record CompleteLessonRequest(Guid? CourseId);

public sealed record LessonProgressDto(Guid Id, Guid CourseId, Guid LessonId, DateTime CompletedAt);

public sealed record CourseProgressDto(
    Guid CourseId,
    int LessonsCompleted,
    List<Guid> CompletedLessonIds,
    int EvaluationsPublished,
    int EvaluationsPassed,
    int ModulesWithRules,
    int ModulesApproved,
    decimal ProgressPercent,
    DateTime? LastActivityAt);

public sealed record MyProgressDto(Guid UserId, List<CourseProgressDto> Courses);

public sealed record SetCompletionRuleRequest(
    Guid CourseId,
    List<Guid>? RequiredLessonIds,
    List<Guid>? RequiredEvaluationIds,
    decimal MinimumScore);

public sealed record CompletionRuleDto(
    Guid Id,
    Guid CourseId,
    Guid ModuleId,
    List<Guid> RequiredLessonIds,
    List<Guid> RequiredEvaluationIds,
    decimal MinimumScore,
    DateTime UpdatedAt);

public sealed record EvaluationRequirementDto(Guid EvaluationId, decimal? BestScore, bool Met);

public sealed record ApprovalStatusDto(
    Guid ModuleId,
    Guid CourseId,
    bool Approved,
    decimal MinimumScore,
    List<Guid> PendingLessonIds,
    List<EvaluationRequirementDto> Evaluations,
    DateTime? CompletedAt);
