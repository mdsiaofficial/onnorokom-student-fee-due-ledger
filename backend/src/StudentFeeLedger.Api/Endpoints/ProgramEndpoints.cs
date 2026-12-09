using FluentValidation;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Contracts.Requests;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Validation;

namespace StudentFeeLedger.Api.Endpoints;

public static class ProgramEndpoints
{
    public static IEndpointRouteBuilder MapProgramEndpoints(this IEndpointRouteBuilder routes)
    {
        var programs = routes.MapGroup("/programs").WithTags("Programs");

        programs.MapPost("", async (
            CreateProgramRequest request,
            IValidator<CreateProgramRequest> validator,
            IProgramService programService,
            CancellationToken cancellationToken) =>
        {
            await validator.ValidateOrThrowAsync(request, "INVALID_PROGRAM_DATA", cancellationToken);
            var result = await programService.CreateAsync(request, cancellationToken);
            return Results.Created($"/programs/{result.Id}", result);
        })
        .WithName("CreateProgram")
        .Produces<ProgramResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        programs.MapGet("", async (IProgramService programService, CancellationToken cancellationToken) =>
            Results.Ok(await programService.ListAsync(cancellationToken)))
        .WithName("GetPrograms")
        .Produces<IReadOnlyList<ProgramResponse>>(StatusCodes.Status200OK);

        routes.MapPatch("/courses/{courseId}", async (
            string courseId,
            UpdateCourseRequest request,
            IValidator<UpdateCourseRequest> validator,
            IProgramService programService,
            CancellationToken cancellationToken) =>
        {
            var parsedId = RouteId.Parse(courseId, "COURSE_NOT_FOUND", "Course");
            await validator.ValidateOrThrowAsync(request, "INVALID_COURSE_DATA", cancellationToken);
            return Results.Ok(await programService.UpdateCourseFeeAsync(parsedId, request, cancellationToken));
        })
        .WithTags("Programs")
        .WithName("UpdateCourseFee")
        .Produces<CourseResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }
}
