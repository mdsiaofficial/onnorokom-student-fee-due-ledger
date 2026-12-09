using System.Globalization;
using FluentValidation;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Contracts.Requests;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Validation;

namespace StudentFeeLedger.Api.Endpoints;

public static class BranchEndpoints
{
    public static IEndpointRouteBuilder MapBranchEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/branches").WithTags("Branches");

        group.MapPost("", async (
            CreateBranchRequest request,
            IValidator<CreateBranchRequest> validator,
            IBranchService branchService,
            CancellationToken cancellationToken) =>
        {
            await validator.ValidateOrThrowAsync(request, "INVALID_BRANCH_DATA", cancellationToken);
            var result = await branchService.CreateAsync(request, cancellationToken);
            return Results.Created($"/branches/{result.Id}", result);
        })
        .WithName("CreateBranch")
        .Produces<BranchResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("", async (IBranchService branchService, CancellationToken cancellationToken) =>
            Results.Ok(await branchService.ListAsync(cancellationToken)))
        .WithName("GetBranches")
        .Produces<IReadOnlyList<BranchResponse>>(StatusCodes.Status200OK);

        group.MapGet("/{branchId}/collections", async (
            string branchId,
            string? date,
            IReportService reportService,
            CancellationToken cancellationToken) =>
        {
            var parsedId = RouteId.Parse(branchId, "BRANCH_NOT_FOUND", "Branch");
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            {
                throw ProblemException.BadRequest("INVALID_DATE", "Query parameter 'date' is required in YYYY-MM-DD format.");
            }

            return Results.Ok(await reportService.GetCollectionsAsync(parsedId, parsedDate, cancellationToken));
        })
        .WithName("GetBranchCollections")
        .Produces<CollectionReportResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{branchId}/due-report", async (
            string branchId,
            IReportService reportService,
            CancellationToken cancellationToken) =>
        {
            var parsedId = RouteId.Parse(branchId, "BRANCH_NOT_FOUND", "Branch");
            return Results.Ok(await reportService.GetDueReportAsync(parsedId, cancellationToken));
        })
        .WithName("GetBranchDueReport")
        .Produces<DueReportResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }
}
