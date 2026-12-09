using System.Text.RegularExpressions;
using FluentValidation;
using FluentValidation.Results;
using StudentFeeLedger.Api.Domain.Exceptions;

namespace StudentFeeLedger.Api.Validation;

public static partial class ValidationExtensions
{
    [GeneratedRegex("^[A-Z][A-Z_]+$")]
    private static partial Regex CodeRegex();

    /// <summary>Throws a 400 whose detail lists every failure; rules may override the code with WithErrorCode("UPPER_SNAKE").</summary>
    public static async Task ValidateOrThrowAsync<T>(
        this IValidator<T> validator, T request, string defaultCode, CancellationToken cancellationToken)
    {
        ValidationResult result = await validator.ValidateAsync(request, cancellationToken);
        if (result.IsValid)
        {
            return;
        }

        var code = result.Errors.Select(e => e.ErrorCode).FirstOrDefault(c => c is not null && CodeRegex().IsMatch(c)) ?? defaultCode;
        throw ProblemException.BadRequest(code, string.Join(" ", result.Errors.Select(e => e.ErrorMessage).Distinct()));
    }
}
