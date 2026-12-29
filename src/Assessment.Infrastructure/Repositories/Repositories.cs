using Assessment.Domain.Entities;
using Assessment.Domain.Enums;
using Assessment.Domain.Repositories;
using Assessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Assessment.Infrastructure.Repositories;

public sealed class EvaluationRepository(AssessmentDbContext db) : IEvaluationRepository
{
    public Task<Evaluation?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Evaluations.Include(e => e.Questions).ThenInclude(q => q.Options)
            .AsSplitQuery().FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<Evaluation>> ListByCourseAsync(Guid courseId, bool onlyPublished, CancellationToken ct = default)
    {
        var query = db.Evaluations.AsNoTracking()
            .Where(e => e.CourseId == courseId && (!onlyPublished || e.Status == EvaluationStatus.Published));
        return await query.Include(e => e.Questions).ThenInclude(q => q.Options)
            .AsSplitQuery().OrderBy(e => e.CreatedAt).ToListAsync(ct);
    }

    public async Task AddAsync(Evaluation evaluation, CancellationToken ct = default) =>
        await db.Evaluations.AddAsync(evaluation, ct);

    public async Task AddQuestionAsync(Question question, CancellationToken ct = default) =>
        await db.Questions.AddAsync(question, ct);
}

public sealed class AttemptRepository(AssessmentDbContext db) : IAttemptRepository
{
    public Task<Attempt?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Attempts.Include(a => a.Answers)
            .Include(a => a.Evaluation).ThenInclude(e => e!.Questions).ThenInclude(q => q.Options)
            .AsSplitQuery().FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<Attempt?> GetInProgressAsync(Guid evaluationId, Guid userId, CancellationToken ct = default) =>
        db.Attempts.FirstOrDefaultAsync(a => a.EvaluationId == evaluationId && a.UserId == userId
                                             && a.Status == AttemptStatus.InProgress, ct);

    public Task<int> CountAsync(Guid evaluationId, Guid userId, CancellationToken ct = default) =>
        db.Attempts.CountAsync(a => a.EvaluationId == evaluationId && a.UserId == userId, ct);

    public async Task<IReadOnlyList<Attempt>> ListByUserAsync(Guid userId, Guid? evaluationId, CancellationToken ct = default) =>
        await db.Attempts.AsNoTracking().Include(a => a.Evaluation)
            .Where(a => a.UserId == userId && (evaluationId == null || a.EvaluationId == evaluationId))
            .ToListAsync(ct);

    public async Task AddAsync(Attempt attempt, CancellationToken ct = default) =>
        await db.Attempts.AddAsync(attempt, ct);

    public async Task<IReadOnlyDictionary<Guid, decimal>> GetBestScoresAsync(Guid userId, IReadOnlyCollection<Guid> evaluationIds, CancellationToken ct = default)
    {
        var rows = await db.Attempts.AsNoTracking()
            .Where(a => a.UserId == userId && a.Status == AttemptStatus.Submitted
                        && a.Score != null && evaluationIds.Contains(a.EvaluationId))
            .GroupBy(a => a.EvaluationId)
            .Select(g => new { Id = g.Key, Best = g.Max(a => a.Score!.Value) })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.Id, r => r.Best);
    }

    public async Task<IReadOnlyCollection<Guid>> GetPassedEvaluationIdsAsync(Guid userId, Guid courseId, CancellationToken ct = default) =>
        await db.Attempts.AsNoTracking()
            .Where(a => a.UserId == userId && a.Passed == true && a.Evaluation!.CourseId == courseId)
            .Select(a => a.EvaluationId).Distinct().ToListAsync(ct);
}

public sealed class ChallengeRepository(AssessmentDbContext db) : IChallengeRepository
{
    public Task<Challenge?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Challenges.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<Challenge>> ListByCourseAsync(Guid courseId, bool onlyPublished, CancellationToken ct = default) =>
        await db.Challenges.AsNoTracking()
            .Where(c => c.CourseId == courseId && (!onlyPublished || c.Status == ChallengeStatus.Published))
            .OrderBy(c => c.CreatedAt).ToListAsync(ct);

    public async Task AddAsync(Challenge challenge, CancellationToken ct = default) =>
        await db.Challenges.AddAsync(challenge, ct);

    public Task<Submission?> GetSubmissionByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Submissions.Include(s => s.Challenge).FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<Submission>> ListSubmissionsByUserAsync(Guid userId, Guid? challengeId, CancellationToken ct = default) =>
        await db.Submissions.AsNoTracking()
            .Where(s => s.UserId == userId && (challengeId == null || s.ChallengeId == challengeId))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Submission>> ListSubmissionsByChallengeAsync(Guid challengeId, CancellationToken ct = default) =>
        await db.Submissions.AsNoTracking().Where(s => s.ChallengeId == challengeId)
            .OrderByDescending(s => s.SubmittedAt).ToListAsync(ct);

    public async Task AddSubmissionAsync(Submission submission, CancellationToken ct = default) =>
        await db.Submissions.AddAsync(submission, ct);
}

public sealed class UnderstandingCheckRepository(AssessmentDbContext db) : IUnderstandingCheckRepository
{
    public Task<UnderstandingCheck?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.UnderstandingChecks.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddAsync(UnderstandingCheck check, CancellationToken ct = default) =>
        await db.UnderstandingChecks.AddAsync(check, ct);

    public Task<UnderstandingCheckResponse?> GetResponseByIdAsync(Guid id, CancellationToken ct = default) =>
        db.UnderstandingCheckResponses.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task AddResponseAsync(UnderstandingCheckResponse response, CancellationToken ct = default) =>
        await db.UnderstandingCheckResponses.AddAsync(response, ct);
}

public sealed class FeedbackRepository(AssessmentDbContext db) : IFeedbackRepository
{
    public async Task AddAsync(FeedbackEntry entry, CancellationToken ct = default) =>
        await db.FeedbackEntries.AddAsync(entry, ct);

    public async Task<IReadOnlyList<FeedbackEntry>> ListByAttemptAsync(Guid attemptId, CancellationToken ct = default) =>
        await db.FeedbackEntries.AsNoTracking().Where(f => f.AttemptId == attemptId)
            .OrderBy(f => f.CreatedAt).ToListAsync(ct);

    public async Task<IReadOnlyList<FeedbackEntry>> ListBySubmissionAsync(Guid submissionId, CancellationToken ct = default) =>
        await db.FeedbackEntries.AsNoTracking().Where(f => f.SubmissionId == submissionId)
            .OrderBy(f => f.CreatedAt).ToListAsync(ct);
}

public sealed class ProgressRepository(AssessmentDbContext db) : IProgressRepository
{
    public Task<LessonProgress?> GetLessonProgressAsync(Guid userId, Guid lessonId, CancellationToken ct = default) =>
        db.LessonProgress.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId && p.LessonId == lessonId, ct);

    public async Task<bool> TryAddLessonProgressAsync(LessonProgress progress, CancellationToken ct = default)
    {
        db.LessonProgress.Add(progress);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(progress).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<IReadOnlyList<LessonProgress>> ListLessonProgressAsync(Guid userId, Guid? courseId, CancellationToken ct = default) =>
        await db.LessonProgress.AsNoTracking()
            .Where(p => p.UserId == userId && (courseId == null || p.CourseId == courseId))
            .OrderBy(p => p.CompletedAt).ToListAsync(ct);

    public Task<ModuleCompletionRule?> GetRuleByModuleAsync(Guid moduleId, CancellationToken ct = default) =>
        db.ModuleCompletionRules.FirstOrDefaultAsync(r => r.ModuleId == moduleId, ct);

    public async Task<IReadOnlyList<ModuleCompletionRule>> ListRulesByCourseAsync(Guid courseId, CancellationToken ct = default) =>
        await db.ModuleCompletionRules.AsNoTracking().Where(r => r.CourseId == courseId).ToListAsync(ct);

    public async Task AddRuleAsync(ModuleCompletionRule rule, CancellationToken ct = default) =>
        await db.ModuleCompletionRules.AddAsync(rule, ct);

    public Task<ModuleCompletion?> GetCompletionAsync(Guid userId, Guid moduleId, CancellationToken ct = default) =>
        db.ModuleCompletions.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == userId && c.ModuleId == moduleId, ct);

    public async Task<IReadOnlyList<ModuleCompletion>> ListCompletionsAsync(Guid userId, Guid? courseId, CancellationToken ct = default) =>
        await db.ModuleCompletions.AsNoTracking()
            .Where(c => c.UserId == userId && (courseId == null || c.CourseId == courseId)).ToListAsync(ct);

    public async Task AddCompletionAsync(ModuleCompletion completion, CancellationToken ct = default) =>
        await db.ModuleCompletions.AddAsync(completion, ct);
}
