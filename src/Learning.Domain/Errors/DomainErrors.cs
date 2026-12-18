namespace Learning.Domain.Errors;

public static class DomainErrors
{
    public static class Category
    {
        public static readonly DomainError AlreadyInactive = new(
            "Category.AlreadyInactive",
            "The category is already inactive.",
            ErrorType.Conflict);
    }

    public static class Course
    {
        public static readonly DomainError MissingTitle = new(
            "Course.MissingTitle",
            "A course must have a non-empty title before publication (RB-03).",
            ErrorType.Conflict);

        public static readonly DomainError MissingLessons = new(
            "Course.MissingLessons",
            "A course must contain at least one module with at least one lesson before publication (RB-03).",
            ErrorType.Conflict);

        public static readonly DomainError AlreadyPublished = new(
            "Course.AlreadyPublished",
            "The course is already published.",
            ErrorType.Conflict);

        public static readonly DomainError NotPublishedForEnrollment = new(
            "Course.NotPublished",
            "Only published courses accept student enrollments (RB-01).",
            ErrorType.Conflict);

        public static readonly DomainError NotPublishedForTutors = new(
            "Course.NotPublishedForTutors",
            "Only published courses can be exposed through the Tutors API content contract.",
            ErrorType.Conflict);

        public static readonly DomainError CatalogReindexRequiresPublished = new(
            "Course.CatalogReindexRequiresPublished",
            "Catalog index repair can only run on already published courses without altering publication state (RB-07).",
            ErrorType.Conflict);

        public static DomainError IncompleteModuleMethodology(string moduleTitle, IReadOnlyCollection<string> missingFields) => new(
            "Course.IncompleteModuleMethodology",
            $"Module '{moduleTitle}' is missing required methodology template fields before publication (RB-12): {string.Join(", ", missingFields)}.",
            ErrorType.Conflict);
    }

    public static class Enrollment
    {
        public static readonly DomainError AlreadyRevoked = new(
            "Enrollment.AlreadyRevoked",
            "The enrollment is already revoked.",
            ErrorType.Conflict);
    }
}
