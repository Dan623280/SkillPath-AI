using Assessment.Domain.Enums;

namespace Assessment.Domain.Entities;

// NOTA: CourseId, ModuleId, LessonId y UserId son referencias externas (Learning / Identity).
// Se guardan solo como Guid, sin Foreign Keys hacia otros esquemas.

public class Evaluation
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public Guid? ModuleId { get; set; }
    public Guid? LessonId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Topic { get; set; }
    /// <summary>Nota mínima para aprobar (0-100).</summary>
    public decimal PassingScore { get; set; }
    public int MaxAttempts { get; set; } = 1;
    public EvaluationStatus Status { get; set; } = EvaluationStatus.Draft;
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public List<Question> Questions { get; set; } = new();
}

public class Question
{
    public Guid Id { get; set; }
    public Guid EvaluationId { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? Topic { get; set; }
    public decimal Points { get; set; } = 1;
    public int Order { get; set; }

    public List<QuestionOption> Options { get; set; } = new();
}

public class QuestionOption
{
    public Guid Id { get; set; }
    public Guid QuestionId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public int Order { get; set; }
}

public class Attempt
{
    public Guid Id { get; set; }
    public Guid EvaluationId { get; set; }
    /// <summary>Tomado siempre del claim <c>sub</c> del JWT.</summary>
    public Guid UserId { get; set; }
    public int AttemptNumber { get; set; }
    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;
    public DateTime StartedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public decimal? Score { get; set; }
    public decimal? EarnedPoints { get; set; }
    public decimal? TotalPoints { get; set; }
    public bool? Passed { get; set; }
    public List<string> TopicsToReinforce { get; set; } = new();

    public Evaluation? Evaluation { get; set; }
    public List<AttemptAnswer> Answers { get; set; } = new();
}

public class AttemptAnswer
{
    public Guid Id { get; set; }
    public Guid AttemptId { get; set; }
    public Guid QuestionId { get; set; }
    public List<Guid> SelectedOptionIds { get; set; } = new();
    public bool IsCorrect { get; set; }
    public decimal PointsAwarded { get; set; }
}

public class ChallengeCriterion
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal MaxPoints { get; set; }
}

public class CriterionScore
{
    public string Name { get; set; } = string.Empty;
    public decimal Points { get; set; }
}

public class Challenge
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public Guid? ModuleId { get; set; }
    public Guid? LessonId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Instructions { get; set; } = string.Empty;
    public List<string> Objectives { get; set; } = new();
    public List<ChallengeCriterion> EvaluationCriteria { get; set; } = new();
    public decimal PassingScore { get; set; }
    public ChallengeStatus Status { get; set; } = ChallengeStatus.Published;
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Submission
{
    public Guid Id { get; set; }
    public Guid ChallengeId { get; set; }
    public Guid UserId { get; set; }
    public string? Content { get; set; }
    public string? Url { get; set; }
    public SubmissionStatus Status { get; set; } = SubmissionStatus.Pending;
    public DateTime SubmittedAt { get; set; }
    public decimal? Score { get; set; }
    public bool? Passed { get; set; }
    public List<CriterionScore> CriteriaScores { get; set; } = new();
    public string? EvaluatorComment { get; set; }
    public Guid? EvaluatedBy { get; set; }
    public DateTime? EvaluatedAt { get; set; }

    public Challenge? Challenge { get; set; }
}

public class UnderstandingCheck
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public Guid? ModuleId { get; set; }
    public Guid? LessonId { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class UnderstandingCheckResponse
{
    public Guid Id { get; set; }
    public Guid UnderstandingCheckId { get; set; }
    public Guid UserId { get; set; }
    public string ResponseText { get; set; } = string.Empty;
    /// <summary>Autoevaluación de confianza 1-5 (opcional).</summary>
    public int? Confidence { get; set; }
    public DateTime SubmittedAt { get; set; }
}

public class FeedbackEntry
{
    public Guid Id { get; set; }
    /// <summary>Alumno destinatario de la retroalimentación.</summary>
    public Guid UserId { get; set; }
    public Guid? AttemptId { get; set; }
    public Guid? SubmissionId { get; set; }
    public Guid? UnderstandingCheckId { get; set; }
    public Guid? UnderstandingCheckResponseId { get; set; }
    public List<string> Strengths { get; set; } = new();
    public List<string> Improvements { get; set; } = new();
    public List<string> NextSteps { get; set; } = new();
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class LessonProgress
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid CourseId { get; set; }
    public Guid LessonId { get; set; }
    public DateTime CompletedAt { get; set; }
}

public class ModuleCompletionRule
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public Guid ModuleId { get; set; }
    public List<Guid> RequiredLessonIds { get; set; } = new();
    public List<Guid> RequiredEvaluationIds { get; set; } = new();
    /// <summary>Nota mínima (0-100) que debe obtenerse en cada evaluación requerida.</summary>
    public decimal MinimumScore { get; set; }
    public Guid UpdatedBy { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class ModuleCompletion
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid CourseId { get; set; }
    public Guid ModuleId { get; set; }
    public DateTime CompletedAt { get; set; }
}
