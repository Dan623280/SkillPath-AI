using Assessment.Domain.Entities;

namespace Assessment.Domain.Repositories;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface IEvaluationRepository
{
    /// <summary>Incluye preguntas y opciones.</summary>
    Task<Evaluation?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Evaluation>> ListByCourseAsync(Guid courseId, bool onlyPublished, CancellationToken ct = default);
    Task AddAsync(Evaluation evaluation, CancellationToken ct = default);
    Task AddQuestionAsync(Question question, CancellationToken ct = default);
}

public interface IAttemptRepository
{
    /// <summary>Incluye respuestas, y la evaluación con preguntas y opciones.</summary>
    Task<Attempt?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Attempt?> GetInProgressAsync(Guid evaluationId, Guid userId, CancellationToken ct = default);
    Task<int> CountAsync(Guid evaluationId, Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<Attempt>> ListByUserAsync(Guid userId, Guid? evaluationId, CancellationToken ct = default);
    Task AddAsync(Attempt attempt, CancellationToken ct = default);
    /// <summary>Mejor nota de intentos enviados por evaluación.</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> GetBestScoresAsync(Guid userId, IReadOnlyCollection<Guid> evaluationIds, CancellationToken ct = default);
    /// <summary>Ids de evaluaciones del curso con al menos un intento aprobado.</summary>
    Task<IReadOnlyCollection<Guid>> GetPassedEvaluationIdsAsync(Guid userId, Guid courseId, CancellationToken ct = default);
}

public interface IChallengeRepository
{
    Task<Challenge?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Challenge>> ListByCourseAsync(Guid courseId, bool onlyPublished, CancellationToken ct = default);
    Task AddAsync(Challenge challenge, CancellationToken ct = default);

    /// <summary>Incluye el reto.</summary>
    Task<Submission?> GetSubmissionByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Submission>> ListSubmissionsByUserAsync(Guid userId, Guid? challengeId, CancellationToken ct = default);
    Task<IReadOnlyList<Submission>> ListSubmissionsByChallengeAsync(Guid challengeId, CancellationToken ct = default);
    Task AddSubmissionAsync(Submission submission, CancellationToken ct = default);
}

public interface IUnderstandingCheckRepository
{
    Task<UnderstandingCheck?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(UnderstandingCheck check, CancellationToken ct = default);
    Task<UnderstandingCheckResponse?> GetResponseByIdAsync(Guid id, CancellationToken ct = default);
    Task AddResponseAsync(UnderstandingCheckResponse response, CancellationToken ct = default);
}

public interface IFeedbackRepository
{
    Task AddAsync(FeedbackEntry entry, CancellationToken ct = default);
    Task<IReadOnlyList<FeedbackEntry>> ListByAttemptAsync(Guid attemptId, CancellationToken ct = default);
    Task<IReadOnlyList<FeedbackEntry>> ListBySubmissionAsync(Guid submissionId, CancellationToken ct = default);
}

public interface IProgressRepository
{
    Task<LessonProgress?> GetLessonProgressAsync(Guid userId, Guid lessonId, CancellationToken ct = default);

    /// <summary>
    /// Inserta el progreso y confirma. Devuelve <c>false</c> si ya existía (índice único user_id + lesson_id),
    /// incluso ante carreras entre peticiones concurrentes.
    /// </summary>
    Task<bool> TryAddLessonProgressAsync(LessonProgress progress, CancellationToken ct = default);
    Task<IReadOnlyList<LessonProgress>> ListLessonProgressAsync(Guid userId, Guid? courseId, CancellationToken ct = default);

    Task<ModuleCompletionRule?> GetRuleByModuleAsync(Guid moduleId, CancellationToken ct = default);
    Task<IReadOnlyList<ModuleCompletionRule>> ListRulesByCourseAsync(Guid courseId, CancellationToken ct = default);
    Task AddRuleAsync(ModuleCompletionRule rule, CancellationToken ct = default);

    Task<ModuleCompletion?> GetCompletionAsync(Guid userId, Guid moduleId, CancellationToken ct = default);
    Task<IReadOnlyList<ModuleCompletion>> ListCompletionsAsync(Guid userId, Guid? courseId, CancellationToken ct = default);
    Task AddCompletionAsync(ModuleCompletion completion, CancellationToken ct = default);
}
