using System.Net;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

public class ReversalTests : IClassFixture<StudentFeeLedgerApiFactory>
{
    private readonly HttpClient _client;

    public ReversalTests(StudentFeeLedgerApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task SamePaymentReversed20TimesInParallel_ExactlyOneSucceeds_DueRestored()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);
        var payment = await _client.PayOkAsync(student.Id, branch.Id, 400);

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            await Task.Yield();
            return await _client.ReverseAsync(payment.Id);
        }));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        foreach (var r in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await r.AssertProblemAsync(HttpStatusCode.Conflict, "ALREADY_REVERSED");
        }

        var detail = await _client.GetStudentAsync(student.Id);
        Assert.Equal(0, detail.Totals.TotalPaid);
        Assert.Equal(1000, detail.Totals.Due);
        Assert.NotNull(detail.Payments.Single().Reversal);
    }

    [Fact]
    public async Task Reversal_ReturnsReversalWithUpdatedTotals_AndSecondAttemptIs409()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);
        var payment = await _client.PayOkAsync(student.Id, branch.Id, 400);

        var reversal = await (await _client.ReverseAsync(payment.Id, "  Wrong student  ")).ReadOkAsync<ReversalResponse>(HttpStatusCode.Created);

        Assert.Equal(payment.Id, reversal.PaymentId);
        Assert.Equal(payment.ReceiptNo, reversal.PaymentReceiptNo);
        Assert.NotEqual(payment.ReceiptNo, reversal.ReceiptNo);
        Assert.Equal(10, reversal.ReceiptNo.Length);
        Assert.StartsWith(payment.ReceiptNo[..3], reversal.ReceiptNo);
        Assert.Equal(long.Parse(payment.ReceiptNo[3..]) + 1, long.Parse(reversal.ReceiptNo[3..]));
        Assert.Equal("Wrong student", reversal.Reason);
        Assert.Equal(400, reversal.Amount);
        Assert.Equal(branch.Id, reversal.Branch.Id);
        Assert.Equal(new PaymentTotals(1000, 0, 1000), reversal.Totals);

        await (await _client.ReverseAsync(payment.Id)).AssertProblemAsync(HttpStatusCode.Conflict, "ALREADY_REVERSED");
    }

    [Fact]
    public async Task ReversedReceiptNumber_IsNeverReissued()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);

        var first = await _client.PayOkAsync(student.Id, branch.Id, 100);
        var reversal = await (await _client.ReverseAsync(first.Id)).ReadOkAsync<ReversalResponse>(HttpStatusCode.Created);
        var second = await _client.PayOkAsync(student.Id, branch.Id, 100);

        // The reversal consumed the next sequence number, so the next payment is first + 2.
        Assert.Equal(long.Parse(first.ReceiptNo[3..]) + 1, long.Parse(reversal.ReceiptNo[3..]));
        Assert.Equal(long.Parse(first.ReceiptNo[3..]) + 2, long.Parse(second.ReceiptNo[3..]));
        Assert.True(long.Parse(second.ReceiptNo) > long.Parse(first.ReceiptNo));
        Assert.NotEqual(first.ReceiptNo, second.ReceiptNo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public async Task Reversal_WithoutReason_Returns400(string? reason)
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);
        var payment = await _client.PayOkAsync(student.Id, branch.Id, 100);

        await (await _client.ReverseAsync(payment.Id, reason)).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_REVERSAL_DATA");

        Assert.Null((await _client.GetStudentAsync(student.Id)).Payments.Single().Reversal);
    }

    [Fact]
    public async Task ConcurrentPaymentsAndReversal_OnSameStudent_StayConsistent()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);
        var seed = await _client.PayOkAsync(student.Id, branch.Id, 500);

        var reverse = Task.Run(() => _client.ReverseAsync(seed.Id));
        var payments = Enumerable.Range(0, 30).Select(_ => Task.Run(() => _client.PayAsync(student.Id, branch.Id, 100))).ToList();
        await Task.WhenAll(payments.Cast<Task>().Append(reverse));

        Assert.Equal(HttpStatusCode.Created, (await reverse).StatusCode);

        var detail = await _client.GetStudentAsync(student.Id);
        var activePaid = detail.Payments.Where(p => p.Reversal is null).Sum(p => p.Amount);
        Assert.Equal(activePaid, detail.Totals.TotalPaid);
        Assert.Equal(1000 - activePaid, detail.Totals.Due);
        Assert.InRange(detail.Totals.Due, 0, 1000);

        var accepted = payments.Count(p => p.Result.StatusCode == HttpStatusCode.Created);
        Assert.Equal(accepted + 1, detail.Payments.Count);

        // numbers are gapless across payments and the reversal (one shared counter)
        var seqs = detail.Payments.Select(p => long.Parse(p.ReceiptNo[3..]))
            .Concat(detail.Payments.Where(p => p.Reversal?.ReceiptNo is not null).Select(p => long.Parse(p.Reversal!.ReceiptNo![3..])))
            .OrderBy(n => n).ToList();
        Assert.Equal(Enumerable.Range(1, seqs.Count).Select(n => (long)n), seqs);
    }
}
