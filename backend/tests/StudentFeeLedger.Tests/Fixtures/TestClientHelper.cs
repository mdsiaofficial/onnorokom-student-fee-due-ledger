using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StudentFeeLedger.Api.Contracts.Responses;
using Xunit;

namespace StudentFeeLedger.Tests.Fixtures;

public record ProblemDetailsResponse(
    string? Type,
    string? Title,
    int? Status,
    string? Code,
    string? Detail);

public static class TestClientHelper
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<T?> ReadJsonAsync<T>(this HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(content, JsonOptions);
    }

    public static async Task<ProblemDetailsResponse?> ReadProblemDetailsAsync(this HttpResponseMessage response) =>
        await response.ReadJsonAsync<ProblemDetailsResponse>();

    public static async Task AssertProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {status} but got {(int)response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = JsonSerializer.Deserialize<ProblemDetailsResponse>(body, JsonOptions);
        Assert.NotNull(problem);
        Assert.Equal(code, problem.Code);
        Assert.Equal((int)status, problem.Status);
        Assert.False(string.IsNullOrWhiteSpace(problem.Detail));
    }

    public static async Task<T> ReadOkAsync<T>(this HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected} but got {(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, JsonOptions)!;
    }

    public static async Task<BranchResponse> NewBranchAsync(this HttpClient client, string prefix = "Branch")
    {
        var response = await client.PostAsJsonAsync("/branches", new { name = $"{prefix}-{Guid.NewGuid():N}" });
        return await response.ReadOkAsync<BranchResponse>(HttpStatusCode.Created);
    }

    /// <summary>Creates a program whose courses are named C1..Cn with the given fees.</summary>
    public static async Task<ProgramResponse> NewProgramAsync(this HttpClient client, params long[] fees)
    {
        var courses = fees.Select((fee, i) => new { name = $"C{i + 1}", fee });
        var response = await client.PostAsJsonAsync("/programs", new { name = $"Program-{Guid.NewGuid():N}", courses });
        return await response.ReadOkAsync<ProgramResponse>(HttpStatusCode.Created);
    }

    public static async Task<StudentDetailResponse> NewStudentAsync(
        this HttpClient client, BranchResponse branch, ProgramResponse program, decimal discountPercent = 0, IEnumerable<Guid>? courseIds = null)
    {
        var response = await client.PostAsJsonAsync("/students", new
        {
            name = $"Student {Guid.NewGuid():N}",
            mobile = "01712345678",
            branchId = branch.Id,
            programId = program.Id,
            courseIds = courseIds ?? program.Courses.Select(c => c.Id),
            discountPercent
        });
        return await response.ReadOkAsync<StudentDetailResponse>(HttpStatusCode.Created);
    }

    /// <summary>A student whose payable is exactly <paramref name="payable"/> (single course, no discount).</summary>
    public static async Task<StudentDetailResponse> NewStudentWithPayableAsync(this HttpClient client, BranchResponse branch, long payable)
    {
        var program = await client.NewProgramAsync(payable);
        return await client.NewStudentAsync(branch, program);
    }

    public static Task<HttpResponseMessage> PayAsync(
        this HttpClient client, Guid studentId, Guid branchId, long amount, string? key = null, DateTimeOffset? receivedAt = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/students/{studentId}/payments")
        {
            Content = JsonContent.Create(new { branchId, amount, receivedAt }, options: JsonOptions)
        };
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        return client.SendAsync(request);
    }

    public static async Task<PaymentResponse> PayOkAsync(
        this HttpClient client, Guid studentId, Guid branchId, long amount, DateTimeOffset? receivedAt = null) =>
        await (await client.PayAsync(studentId, branchId, amount, receivedAt: receivedAt)).ReadOkAsync<PaymentResponse>(HttpStatusCode.Created);

    public static Task<HttpResponseMessage> ReverseAsync(this HttpClient client, Guid paymentId, string? reason = "Entered by mistake") =>
        client.PostAsJsonAsync($"/payments/{paymentId}/reversal", new { reason });

    public static async Task<StudentDetailResponse> GetStudentAsync(this HttpClient client, Guid studentId) =>
        await (await client.GetAsync($"/students/{studentId}")).ReadOkAsync<StudentDetailResponse>(HttpStatusCode.OK);

    public static async Task<CollectionReportResponse> GetCollectionsAsync(this HttpClient client, Guid branchId, string date) =>
        await (await client.GetAsync($"/branches/{branchId}/collections?date={date}")).ReadOkAsync<CollectionReportResponse>(HttpStatusCode.OK);
}
