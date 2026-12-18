namespace Learning.Application.Exceptions;

public sealed class NotFoundException : Exception
{
    public string ErrorCode { get; }

    public NotFoundException(string message, string errorCode = "Resource.NotFound")
        : base(message)
    {
        ErrorCode = errorCode;
    }
}

public sealed class ConflictException : Exception
{
    public string ErrorCode { get; }

    public ConflictException(string message, string errorCode = "Resource.Conflict")
        : base(message)
    {
        ErrorCode = errorCode;
    }
}

public sealed class ForbiddenAccessException : Exception
{
    public string ErrorCode { get; }

    public ForbiddenAccessException(string message, string errorCode = "Auth.Forbidden")
        : base(message)
    {
        ErrorCode = errorCode;
    }
}

public sealed class UnauthorizedException : Exception
{
    public string ErrorCode { get; }

    public UnauthorizedException(string message, string errorCode = "Auth.Unauthorized")
        : base(message)
    {
        ErrorCode = errorCode;
    }
}

public sealed class ValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationException(IDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        Errors = new Dictionary<string, string[]>(errors);
    }
}

public sealed class ExternalServiceUnavailableException : Exception
{
    public string ServiceName { get; }
    public string ErrorCode { get; }

    public ExternalServiceUnavailableException(string serviceName, string message)
        : base(message)
    {
        ServiceName = serviceName;
        ErrorCode = $"Dependency.{serviceName}Unavailable";
    }
}
