using Assessment.Application.Common;
using Assessment.Application.Dtos;
using Assessment.Domain.Entities;

namespace Assessment.Application.Services;

internal static class Mapper
{
    public static QuestionDto ToDto(Question q, bool revealCorrect) => new(
        q.Id, q.Text, q.Topic, q.Points, q.Order,
        q.Options.OrderBy(o => o.Order)
            .Select(o => new OptionDto(o.Id, o.Text, o.Order, revealCorrect ? o.IsCorrect : null))
            .ToList());

    public static EvaluationDto ToDto(Evaluation e, bool revealCorrect) => new(
        e.Id, e.CourseId, e.ModuleId, e.LessonId, e.Title, e.Description, e.Topic,
        e.PassingScore, e.MaxAttempts, e.Status, e.CreatedAt, e.UpdatedAt,
        e.Questions.OrderBy(q => q.Order).Select(q => ToDto(q, revealCorrect)).ToList());

    public static ChallengeDto ToDto(Challenge c) => new(
        c.Id, c.CourseId, c.ModuleId, c.LessonId, c.Title, c.Description, c.Instructions,
        c.Objectives.ToList(),
        c.EvaluationCriteria.Select(x => new CriterionDto(x.Name, x.Description, x.MaxPoints)).ToList(),
        c.PassingScore, c.Status, c.CreatedAt);

    public static SubmissionDto ToDto(Submission s) => new(
        s.Id, s.ChallengeId, s.UserId, s.Content, s.Url, s.Status, s.SubmittedAt, s.Score, s.Passed,
        s.CriteriaScores.Select(x => new CriterionScoreDto(x.Name, x.Points)).ToList(),
        s.EvaluatorComment, s.EvaluatedAt);

    public static FeedbackDto ToDto(FeedbackEntry f) => new(
        f.Id, f.AttemptId, f.SubmissionId, f.UnderstandingCheckId, f.UnderstandingCheckResponseId,
        f.Strengths.ToList(), f.Improvements.ToList(), f.NextSteps.ToList(), f.CreatedAt);

    public static AttemptSummaryDto ToSummary(Attempt a) => new(
        a.Id, a.EvaluationId, a.AttemptNumber, a.Status, a.StartedAt, a.SubmittedAt, a.Score, a.Passed);

    public static CompletionRuleDto ToDto(ModuleCompletionRule r) => new(
        r.Id, r.CourseId, r.ModuleId, r.RequiredLessonIds.ToList(), r.RequiredEvaluationIds.ToList(),
        r.MinimumScore, r.UpdatedAt);
}
