using System.Text.RegularExpressions;
using StudentFeeLedger.Api.Domain.Exceptions;

namespace StudentFeeLedger.Api.Validation;

public static partial class IdempotencyKeyValidation
{
    public const string HeaderName = "Idempotency-Key";

    [GeneratedRegex(@"^\S{8,100}$", RegexOptions.Compiled)]
    private static partial Regex KeyRegex();

    public static string ExtractAndValidate(HttpContext httpContext)
    {
        if (!httpContext.Request.Headers.TryGetValue(HeaderName, out var values) || values.Count == 0 || string.IsNullOrWhiteSpace(values.ToString()))
        {
            throw ProblemException.BadRequest("IDEMPOTENCY_KEY_REQUIRED", $"Header '{HeaderName}' is required.");
        }

        var key = values.ToString().Trim();
        if (!KeyRegex().IsMatch(key))
        {
            throw ProblemException.BadRequest("INVALID_IDEMPOTENCY_KEY", $"Header '{HeaderName}' must be 8 to 100 characters with no spaces.");
        }

        return key;
    }
}
