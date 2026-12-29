using Assessment.Domain.Entities;

namespace Assessment.Application.Services;

public sealed record GradedAnswer(Guid QuestionId, List<Guid> SelectedOptionIds, bool IsCorrect, decimal PointsAwarded);

public sealed record GradeResult(
    decimal Score,
    decimal EarnedPoints,
    decimal TotalPoints,
    bool Passed,
    List<string> TopicsToReinforce,
    List<GradedAnswer> Answers);

/// <summary>
/// Cálculo automático de resultados. Una pregunta es correcta solo si el conjunto de opciones
/// seleccionadas coincide exactamente con el conjunto de opciones correctas (todo o nada).
/// </summary>
public static class AttemptGrader
{
    public const string DefaultTopic = "General";

    public static GradeResult Grade(Evaluation evaluation, IReadOnlyDictionary<Guid, List<Guid>> selections)
    {
        decimal earned = 0, total = 0;
        var answers = new List<GradedAnswer>();
        var failedTopics = new List<string>();

        foreach (var q in evaluation.Questions.OrderBy(q => q.Order))
        {
            total += q.Points;
            selections.TryGetValue(q.Id, out var selected);
            selected ??= new List<Guid>();

            var correct = q.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet();
            var isCorrect = correct.Count > 0 && correct.SetEquals(selected);
            var points = isCorrect ? q.Points : 0m;
            earned += points;
            answers.Add(new GradedAnswer(q.Id, selected, isCorrect, points));

            if (!isCorrect)
            {
                failedTopics.Add(string.IsNullOrWhiteSpace(q.Topic)
                    ? (string.IsNullOrWhiteSpace(evaluation.Topic) ? DefaultTopic : evaluation.Topic!)
                    : q.Topic!);
            }
        }

        var score = total == 0 ? 0m : Math.Round(earned / total * 100m, 2);
        var topics = failedTopics
            .GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.InvariantCultureIgnoreCase)
            .Select(g => g.First())
            .ToList();

        return new GradeResult(score, earned, total, score >= evaluation.PassingScore, topics, answers);
    }
}
