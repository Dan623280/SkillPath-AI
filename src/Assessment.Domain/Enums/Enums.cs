namespace Assessment.Domain.Enums;

/// <summary>Estado de una evaluación (HU-17).</summary>
public enum EvaluationStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2
}

public enum AttemptStatus
{
    InProgress = 0,
    Submitted = 1
}

public enum ChallengeStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2
}

public enum SubmissionStatus
{
    Pending = 0,
    Evaluated = 1
}
