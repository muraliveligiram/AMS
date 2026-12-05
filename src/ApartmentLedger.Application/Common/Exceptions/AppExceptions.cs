namespace ApartmentLedger.Application.Common.Exceptions;

/// <summary>Base type for expected, client-facing errors. Mapped to ProblemDetails by the API.</summary>
public abstract class AppException(string message) : Exception(message);

/// <summary>404 – the resource does not exist (or is soft-deleted).</summary>
public sealed class NotFoundException(string message) : AppException(message)
{
    public static NotFoundException For(string entity, object key) => new($"{entity} '{key}' was not found.");
}

/// <summary>409 – the request conflicts with existing data (duplicates, in-use records).</summary>
public sealed class ConflictException(string message) : AppException(message);

/// <summary>403 – the caller is authenticated but may not touch this resource.</summary>
public sealed class ForbiddenAccessException(string message = "You do not have access to this resource.") : AppException(message);

/// <summary>400 – a business rule (not a simple field validation) was violated.</summary>
public sealed class BusinessRuleException(string message) : AppException(message);

/// <summary>401 – credentials or refresh token are invalid.</summary>
public sealed class UnauthorizedException(string message = "Invalid credentials.") : AppException(message);
