using FluentValidation;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Contracts.Requests;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Validation;

namespace StudentFeeLedger.Api.Endpoints;

public static class PaymentEndpoints
{
    public static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/payments").WithTags("Payments");

        group.MapPost("/{paymentId}/reversal", async (
            string paymentId,
            ReversePaymentRequest request,
            IValidator<ReversePaymentRequest> validator,
            IPaymentService paymentService,
            CancellationToken cancellationToken) =>
        {
            var parsedId = RouteId.Parse(paymentId, "PAYMENT_NOT_FOUND", "Payment");
            await validator.ValidateOrThrowAsync(request, "INVALID_REVERSAL_DATA", cancellationToken);
            var result = await paymentService.ReverseAsync(parsedId, request, cancellationToken);
            return Results.Created($"/payments/{parsedId}/reversal", result);
        })
        .WithName("ReversePayment")
        .Produces<ReversalResponse>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        return routes;
    }
}
