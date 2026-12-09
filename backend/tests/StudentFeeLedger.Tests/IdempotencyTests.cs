using System.Net;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

public class IdempotencyTests : IClassFixture<StudentFeeLedgerApiFactory>
{
    private readonly HttpClient _client;

    public IdempotencyTests(StudentFeeLedgerApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task SameKeyTwice_CreatesOnePayment_AndReplaysTheOriginal()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);
        var key = Guid.NewGuid().ToString();

        var first = await _client.PayAsync(student.Id, branch.Id, 300, key);
        var second = await _client.PayAsync(student.Id, branch.Id, 300, key);

        var created = await first.ReadOkAsync<PaymentResponse>(HttpStatusCode.Created);
        var replay = await second.ReadOkAsync<PaymentResponse>(HttpStatusCode.OK);
        Assert.False(created.Replayed);
        Assert.True(replay.Replayed);
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(created.Id, replay.Id);
        Assert.Equal(created.ReceiptNo, replay.ReceiptNo);
        Assert.Single((await _client.GetStudentAsync(student.Id)).Payments);
    }

    [Fact]
    public async Task SameKey20InParallel_CreatesExactlyOnePayment()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            await Task.Yield();
            return await _client.PayAsync(student.Id, branch.Id, 300, key);
        }));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        var bodies = await Task.WhenAll(responses.Select(r => r.ReadJsonAsync<PaymentResponse>()));
        Assert.Single(bodies.Select(b => b!.ReceiptNo).Distinct());

        var detail = await _client.GetStudentAsync(student.Id);
        Assert.Single(detail.Payments);
        Assert.Equal(300, detail.Totals.TotalPaid);
    }

    [Fact]
    public async Task Replay_StillSucceeds_WhenStudentIsFullyPaidInTheMeantime()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 500);
        var key = Guid.NewGuid().ToString();

        (await _client.PayAsync(student.Id, branch.Id, 500, key)).EnsureSuccessStatusCode();

        var replay = await _client.PayAsync(student.Id, branch.Id, 500, key);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
    }

    [Fact]
    public async Task KeyReusedForDifferentPayment_Returns422()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);
        var other = await _client.NewStudentWithPayableAsync(branch, 1000);
        var key = Guid.NewGuid().ToString();

        (await _client.PayAsync(student.Id, branch.Id, 100, key)).EnsureSuccessStatusCode();

        await (await _client.PayAsync(student.Id, branch.Id, 200, key)).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");
        await (await _client.PayAsync(other.Id, branch.Id, 100, key)).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");
    }

    [Fact]
    public async Task MissingOrMalformedKey_Returns400()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);

        var noHeader = await _client.PostAsJsonAsyncNoKey(student.Id, branch.Id, 100);
        await noHeader.AssertProblemAsync(HttpStatusCode.BadRequest, "IDEMPOTENCY_KEY_REQUIRED");

        await (await _client.PayAsync(student.Id, branch.Id, 100, "short")).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_IDEMPOTENCY_KEY");
        await (await _client.PayAsync(student.Id, branch.Id, 100, new string('k', 101))).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_IDEMPOTENCY_KEY");

        Assert.Empty((await _client.GetStudentAsync(student.Id)).Payments);
    }
}

internal static class IdempotencyTestExtensions
{
    public static Task<HttpResponseMessage> PostAsJsonAsyncNoKey(this HttpClient client, Guid studentId, Guid branchId, long amount) =>
        System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(client, $"/students/{studentId}/payments", new { branchId, amount });
}
