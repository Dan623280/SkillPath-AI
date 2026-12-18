using Learning.Domain.Common;

namespace Learning.Domain.ValueObjects;

/// <summary>
/// Reusable pedagogical methodology template per module (RB-12):
/// learning objective, theory summary, doubts guidance, self-explanation prompt,
/// practical challenge, evaluation rubric, feedback guidelines, and advancement criteria.
/// </summary>
public sealed class ModuleMethodologyTemplate : ValueObject
{
    public string LearningObjective { get; private set; } = string.Empty;
    public string TheorySummary { get; private set; } = string.Empty;
    public string DoubtsGuidance { get; private set; } = string.Empty;
    public string SelfExplanationPrompt { get; private set; } = string.Empty;
    public string ChallengeStatement { get; private set; } = string.Empty;
    public string EvaluationRubric { get; private set; } = string.Empty;
    public string FeedbackGuidelines { get; private set; } = string.Empty;
    public string AdvancementCriteria { get; private set; } = string.Empty;

    private ModuleMethodologyTemplate()
    {
    }

    private ModuleMethodologyTemplate(
        string learningObjective,
        string theorySummary,
        string doubtsGuidance,
        string selfExplanationPrompt,
        string challengeStatement,
        string evaluationRubric,
        string feedbackGuidelines,
        string advancementCriteria)
    {
        LearningObjective = learningObjective;
        TheorySummary = theorySummary;
        DoubtsGuidance = doubtsGuidance;
        SelfExplanationPrompt = selfExplanationPrompt;
        ChallengeStatement = challengeStatement;
        EvaluationRubric = evaluationRubric;
        FeedbackGuidelines = feedbackGuidelines;
        AdvancementCriteria = advancementCriteria;
    }

    public static ModuleMethodologyTemplate Create(
        string? learningObjective,
        string? theorySummary,
        string? doubtsGuidance,
        string? selfExplanationPrompt,
        string? challengeStatement,
        string? evaluationRubric,
        string? feedbackGuidelines,
        string? advancementCriteria) =>
        new(
            learningObjective?.Trim() ?? string.Empty,
            theorySummary?.Trim() ?? string.Empty,
            doubtsGuidance?.Trim() ?? string.Empty,
            selfExplanationPrompt?.Trim() ?? string.Empty,
            challengeStatement?.Trim() ?? string.Empty,
            evaluationRubric?.Trim() ?? string.Empty,
            feedbackGuidelines?.Trim() ?? string.Empty,
            advancementCriteria?.Trim() ?? string.Empty);

    public IReadOnlyList<string> GetMissingRequiredFields()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(LearningObjective)) missing.Add(nameof(LearningObjective));
        if (string.IsNullOrWhiteSpace(TheorySummary)) missing.Add(nameof(TheorySummary));
        if (string.IsNullOrWhiteSpace(DoubtsGuidance)) missing.Add(nameof(DoubtsGuidance));
        if (string.IsNullOrWhiteSpace(SelfExplanationPrompt)) missing.Add(nameof(SelfExplanationPrompt));
        if (string.IsNullOrWhiteSpace(ChallengeStatement)) missing.Add(nameof(ChallengeStatement));
        if (string.IsNullOrWhiteSpace(EvaluationRubric)) missing.Add(nameof(EvaluationRubric));
        if (string.IsNullOrWhiteSpace(FeedbackGuidelines)) missing.Add(nameof(FeedbackGuidelines));
        if (string.IsNullOrWhiteSpace(AdvancementCriteria)) missing.Add(nameof(AdvancementCriteria));
        return missing;
    }

    public bool IsComplete() => GetMissingRequiredFields().Count == 0;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return LearningObjective;
        yield return TheorySummary;
        yield return DoubtsGuidance;
        yield return SelfExplanationPrompt;
        yield return ChallengeStatement;
        yield return EvaluationRubric;
        yield return FeedbackGuidelines;
        yield return AdvancementCriteria;
    }
}
