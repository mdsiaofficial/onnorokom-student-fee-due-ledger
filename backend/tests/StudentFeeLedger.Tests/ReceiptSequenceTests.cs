using System.Net;
using System.Text.RegularExpressions;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

public class ReceiptSequenceTests : IClassFixture<StudentFeeLedgerApiFactory>
{
    private readonly HttpClient _client;

    public ReceiptSequenceTests(StudentFeeLedgerApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ParallelPaymentsAcrossStudentsAndBranches_ReceiptsAreGaplessUniqueAndPrefixed()
    {
        var branchA = await _client.NewBranchAsync("SeqA");
        var branchB = await _client.NewBranchAsync("SeqB");
        Assert.NotEqual(branchA.Code, branchB.Code);

        // 20 students are paid at each branch's counter; every student is admitted at A, so B's receipts
        // belong to the cashier branch, not the admission branch.
        const int studentsPerBranch = 20;
        var students = new List<StudentDetailResponse>();
        for (var i = 0; i < studentsPerBranch * 2; i++)
        {
            students.Add(await _client.NewStudentWithPayableAsync(branchA, 100));
        }

        // Each student can take two payments of 40; the third overpays and must fail with 422 without burning a number.
        var work = new List<Task<(Guid BranchId, HttpResponseMessage Response)>>();
        for (var i = 0; i < students.Count; i++)
        {
            var student = students[i];
            var branch = i < studentsPerBranch ? branchA : branchB;
            for (var attempt = 0; attempt < 3; attempt++)
            {
                work.Add(Task.Run(async () => (branch.Id, await _client.PayAsync(student.Id, branch.Id, 40))));
            }
        }

        var results = await Task.WhenAll(work);

        var succeeded = new List<(Guid BranchId, PaymentResponse Payment)>();
        foreach (var (branchId, response) in results)
        {
            if (response.StatusCode == HttpStatusCode.Created)
            {
                succeeded.Add((branchId, (await response.ReadJsonAsync<PaymentResponse>())!));
            }
            else
            {
                await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "AMOUNT_EXCEEDS_DUE");
            }
        }

        Assert.Contains(results, r => r.Response.StatusCode == HttpStatusCode.UnprocessableEntity);
        Assert.All(succeeded, s => Assert.Matches(new Regex(@"^\d{10}$"), s.Payment.ReceiptNo));
        Assert.Equal(succeeded.Count, succeeded.Select(s => s.Payment.ReceiptNo).Distinct().Count());

        foreach (var branch in new[] { branchA, branchB })
        {
            var receipts = succeeded.Where(s => s.BranchId == branch.Id).Select(s => s.Payment.ReceiptNo).ToList();
            Assert.NotEmpty(receipts);
            Assert.All(receipts, r => Assert.StartsWith(branch.Code.ToString("D3"), r));

            var sequence = receipts.Select(r => long.Parse(r[3..])).OrderBy(n => n).ToList();
            Assert.Equal(Enumerable.Range(1, receipts.Count).Select(n => (long)n), sequence);
        }

        Assert.Equal(studentsPerBranch * 2, succeeded.Count(s => s.BranchId == branchA.Id));
        Assert.Equal(studentsPerBranch * 2, succeeded.Count(s => s.BranchId == branchB.Id));
    }

    [Fact]
    public async Task Receipts_StartAtOneAndFormatIsBranchCodePlusSevenDigitSequence()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 500);

        var first = await _client.PayOkAsync(student.Id, branch.Id, 100);
        var second = await _client.PayOkAsync(student.Id, branch.Id, 100);

        Assert.Equal($"{branch.Code:D3}0000001", first.ReceiptNo);
        Assert.Equal($"{branch.Code:D3}0000002", second.ReceiptNo);
    }

    [Fact]
    public async Task RejectedPayments_DoNotConsumeReceiptNumbers()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 100);

        var first = await _client.PayOkAsync(student.Id, branch.Id, 60);
        (await _client.PayAsync(student.Id, branch.Id, 60)).Dispose();
        (await _client.PayAsync(student.Id, branch.Id, 1_000_000)).Dispose();
        var second = await _client.PayOkAsync(student.Id, branch.Id, 40);

        Assert.Equal(long.Parse(first.ReceiptNo[3..]) + 1, long.Parse(second.ReceiptNo[3..]));
    }
}
