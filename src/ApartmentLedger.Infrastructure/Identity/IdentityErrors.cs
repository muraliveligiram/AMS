using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;

namespace ApartmentLedger.Infrastructure.Identity;

internal static class IdentityErrors
{
    /// <summary>Turns a failed IdentityResult into a FluentValidation exception (→ 400 ProblemDetails).</summary>
    public static void ThrowIfFailed(this IdentityResult result, string propertyName = "")
    {
        if (result.Succeeded) return;
        throw new ValidationException(result.Errors.Select(e => new ValidationFailure(
            string.IsNullOrEmpty(propertyName) ? MapProperty(e.Code) : propertyName, e.Description)));
    }

    private static string MapProperty(string code) =>
        code.StartsWith("Password", StringComparison.Ordinal) ? "Password"
        : code.Contains("Email", StringComparison.Ordinal) || code.Contains("UserName", StringComparison.Ordinal) ? "Email"
        : string.Empty;
}
