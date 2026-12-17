namespace ComplaintsAPI.Domain.Complaints;

public static class ComplaintStatuses
{
    public const string Received = "Recibida";
    public const string Classified = "Clasificada";
    public const string ManualReview = "Revisión manual";
    public const string InProgress = "En atención";
    public const string Resolved = "Resuelta";
    public const decimal MinimumAutomaticConfidence = 0.70m;

    public static bool CanClassify(string status) => status is Received or Classified or ManualReview;

    public static bool IsKnown(string status) => status is Received or Classified or ManualReview or InProgress or Resolved;

    public static bool CanTransitionTo(string current, string next) =>
        (current, next) is (Received or Classified or ManualReview, InProgress) or (InProgress, Resolved);

    public static string AfterClassification(Classification? classification)
    {
        if (classification is null)
        {
            return ManualReview;
        }

        if (classification.ClassifiedByUserId is null
            && (classification.Confidence is null or < MinimumAutomaticConfidence || classification.Module == "Otro"))
        {
            return ManualReview;
        }

        return Classified;
    }
}
