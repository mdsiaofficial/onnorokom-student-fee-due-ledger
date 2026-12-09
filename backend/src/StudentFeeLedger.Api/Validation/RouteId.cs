using StudentFeeLedger.Api.Domain.Exceptions;

namespace StudentFeeLedger.Api.Validation;

public static class RouteId
{
    // A malformed id can never match a row, so it is reported as the same 404 an unknown id gets.
    public static Guid Parse(string raw, string notFoundCode, string entity) =>
        Guid.TryParse(raw, out var id)
            ? id
            : throw ProblemException.NotFound(notFoundCode, $"{entity} with ID '{raw}' was not found.");
}
