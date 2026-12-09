using System.Net;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

public class ConcurrentPaymentsTests : IClassFixture<StudentFeeLedgerApiFactory>
{
    private readonly HttpClient _client;

    public ConcurrentPaymentsTests(StudentFeeLedgerApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ParallelPayments_NeverExceedPayable_AcceptedSumEqualsPayable()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);

        // 150 attempts of 10 against a payable of 1000: exactly 100 can fit.
        var responses = await Task.WhenAll(Enumerable.Range(0, 150).Select(async _ =>
        {
            await Task.Yield();
            return await _client.PayAsync(student.Id, branch.Id, 10);
        }));

        var accepted = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(100, accepted);
        foreach (var rejected in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await rejected.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "AMOUNT_EXCEEDS_DUE");
        }

        var detail = await _client.GetStudentAsync(student.Id);
        Assert.Equal(1000, detail.Totals.TotalPaid);
        Assert.Equal(0, detail.Totals.Due);
        Assert.Equal(100, detail.Payments.Count);
        Assert.Equal(1000, detail.Payments.Sum(p => p.Amount));
    }

    [Fact]
    public async Task ParallelPayments_MixedAmounts_DueNeverNegative()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);

        var responses = await Task.WhenAll(Enumerable.Range(0, 120).Select(async i =>
        {
            await Task.Yield();
            return await _client.PayAsync(student.Id, branch.Id, 7 + i % 9);
        }));

        var acceptedSum = 0L;
        foreach (var r in responses.Where(r => r.StatusCode == HttpStatusCode.Created))
        {
            acceptedSum += (await r.ReadJsonAsync<PaymentResponse>())!.Amount;
        }

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.UnprocessableEntity));
        Assert.True(acceptedSum <= 1000);

        var detail = await _client.GetStudentAsync(student.Id);
        Assert.Equal(acceptedSum, detail.Totals.TotalPaid);
        Assert.Equal(1000 - acceptedSum, detail.Totals.Due);
        Assert.True(detail.Totals.Due >= 0);
    }
}
