namespace WorkSphere.Application.Common.Exceptions;

public abstract class AppException : Exception
{
    public int StatusCode { get; }
    public string Title { get; }

    protected AppException(string message, int statusCode, string title) : base(message)
    {
        StatusCode = statusCode;
        Title = title;
    }
}

public class NotFoundException : AppException
{
    public NotFoundException(string message) : base(message, 404, "Resource Not Found") { }
    public NotFoundException(string name, object key) : base($"{name} ({key}) was not found.", 404, "Resource Not Found") { }
}

public class BadRequestException : AppException
{
    public BadRequestException(string message) : base(message, 400, "Bad Request") { }
}

public class UnauthorizedException : AppException
{
    public UnauthorizedException(string message = "Authentication is required or token is invalid.")
        : base(message, 401, "Unauthorized") { }
}

public class ForbiddenException : AppException
{
    public ForbiddenException(string message = "You do not have permission to perform this action.")
        : base(message, 403, "Forbidden") { }
}

public class ConflictException : AppException
{
    public ConflictException(string message) : base(message, 409, "Conflict") { }
}

public class ValidationException : AppException
{
    public IDictionary<string, string[]> Errors { get; }

    public ValidationException(IDictionary<string, string[]> errors)
        : base("One or more validation failures have occurred.", 400, "Validation Error")
    {
        Errors = errors;
    }
}
