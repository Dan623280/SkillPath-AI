namespace Learning.Domain.Errors;

public enum ErrorType
{
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Forbidden = 4,
    Failure = 5
}

public sealed record DomainError(string Code, string Description, ErrorType Type);
