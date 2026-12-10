using FluentValidation;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Contracts.Requests;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Validation;

namespace StudentFeeLedger.Api.Endpoints;

public static class StudentEndpoints
{
    private const int DefaultListLimit = 200;
    private const int MaxListLimit = 1000;

    public static IEndpointRouteBuilder MapStudentEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/students").WithTags("Students");

        group.MapPost("", async (
            CreateStudentRequest request,
            IValidator<CreateStudentRequest> validator,
            IStudentService studentService,
            CancellationToken cancellationToken) =>
        {
            await validator.ValidateOrThrowAsync(request, "INVALID_STUDENT_DATA", cancellationToken);
            var result = await studentService.AdmitAsync(request, cancellationToken);
            return Results.Created($"/students/{result.Id}", result);
        })
        .WithName("AdmitStudent")
        .Produces<StudentDetailResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // shortcut: newest-first list capped by `limit` (default 200, max 1000) instead of paging; add keyset paging when needed.
        group.MapGet("", async (
            string? search,
            string? name,
            string? mobile,
            string? branchId,
            string? programId,
            int? limit,
            IStudentService studentService,
            CancellationToken cancellationToken) =>
        {
            Guid? parsedBranch = null;
            if (!string.IsNullOrWhiteSpace(branchId))
            {
                parsedBranch = RouteId.Parse(branchId, "BRANCH_NOT_FOUND", "Branch");
            }

            Guid? parsedProgram = null;
            if (!string.IsNullOrWhiteSpace(programId))
            {
                parsedProgram = RouteId.Parse(programId, "PROGRAM_NOT_FOUND", "Program");
            }

            if (limit is < 1 or > MaxListLimit)
            {
                throw ProblemException.BadRequest("INVALID_LIMIT", $"limit must be between 1 and {MaxListLimit}.");
            }

            return Results.Ok(await studentService.ListAsync(search, name, mobile, parsedBranch, parsedProgram, limit ?? DefaultListLimit, cancellationToken));
        })
        .WithName("GetStudents")
        .Produces<IReadOnlyList<StudentListItem>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{studentId}", async (
            string studentId,
            IStudentService studentService,
            CancellationToken cancellationToken) =>
        {
            var parsedId = RouteId.Parse(studentId, "STUDENT_NOT_FOUND", "Student");
            return Results.Ok(await studentService.GetAsync(parsedId, cancellationToken));
        })
        .WithName("GetStudentById")
        .Produces<StudentDetailResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{studentId}/payments", async (
            string studentId,
            CreatePaymentRequest request,
            HttpContext httpContext,
            IValidator<CreatePaymentRequest> validator,
            IPaymentService paymentService,
            CancellationToken cancellationToken) =>
        {
            var parsedId = RouteId.Parse(studentId, "STUDENT_NOT_FOUND", "Student");
            var key = IdempotencyKeyValidation.ExtractAndValidate(httpContext);
            await validator.ValidateOrThrowAsync(request, "INVALID_PAYMENT_DATA", cancellationToken);

            var result = await paymentService.CreateAsync(parsedId, key, request, cancellationToken);
            if (result.Replayed)
            {
                httpContext.Response.Headers["Idempotent-Replayed"] = "true";
                return Results.Ok(result);
            }

            return Results.Created($"/students/{parsedId}", result);
        })
        .WithName("CreatePayment")
        .Produces<PaymentResponse>(StatusCodes.Status201Created)
        .Produces<PaymentResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return routes;
    }
}
