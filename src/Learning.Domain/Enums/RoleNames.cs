namespace Learning.Domain.Enums;

public static class RoleNames
{
    public const string Student = "Alumno";
    public const string Teacher = "Profesor";
    public const string Admin = "Administrador";

    public const string TeacherOrAdmin = $"{Teacher},{Admin}";
    public const string AnyAuthenticated = $"{Student},{Teacher},{Admin}";

    public static bool IsValid(string? role) =>
        string.Equals(role, Student, StringComparison.Ordinal) ||
        string.Equals(role, Teacher, StringComparison.Ordinal) ||
        string.Equals(role, Admin, StringComparison.Ordinal);
}
