using System.Net;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

public class CollectionReportTests : IClassFixture<StudentFeeLedgerApiFactory>
{
    private readonly HttpClient _client;

    public CollectionReportTests(StudentFeeLedgerApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task DayBoundaries_UseDhakaTime()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 10000);

        // 17:59:59Z = 23:59:59 in Dhaka (Mar 10); 18:00:00Z = 00:00:00 in Dhaka (Mar 11)
        var lastSecond = await _client.PayOkAsync(student.Id, branch.Id, 100, DateTimeOffset.Parse("2025-03-10T17:59:59Z"));
        var firstSecond = await _client.PayOkAsync(student.Id, branch.Id, 200, DateTimeOffset.Parse("2025-03-10T18:00:00Z"));
        var startOfDay = await _client.PayOkAsync(student.Id, branch.Id, 400, DateTimeOffset.Parse("2025-03-09T18:00:00Z"));

        var mar10 = await _client.GetCollectionsAsync(branch.Id, "2025-03-10");
        var mar11 = await _client.GetCollectionsAsync(branch.Id, "2025-03-11");

        Assert.Equal("2025-03-10", mar10.Date);
        Assert.Equal(branch.Id, mar10.Branch.Id);
        Assert.Equal(new[] { lastSecond.ReceiptNo, startOfDay.ReceiptNo }.Order(), mar10.Payments.Select(p => p.ReceiptNo).Order());
        Assert.Equal(500, mar10.Totals.PaymentsTotal);
        Assert.Equal([firstSecond.ReceiptNo], mar11.Payments.Select(p => p.ReceiptNo));
        Assert.Equal(200, mar11.Totals.PaymentsTotal);
        Assert.Equal(student.Name, mar11.Payments.Single().StudentName);
    }

    [Fact]
    public async Task Reversal_IsCountedOnReversalDay_WhileOriginalDayStaysUnchanged()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 10000);
        var old = await _client.PayOkAsync(student.Id, branch.Id, 300, DateTimeOffset.Parse("2025-03-10T05:00:00Z"));

        var before = await _client.GetCollectionsAsync(branch.Id, "2025-03-10");

        var reversal = await (await _client.ReverseAsync(old.Id, "Wrong amount")).ReadOkAsync<ReversalResponse>(HttpStatusCode.Created);

        var after = await _client.GetCollectionsAsync(branch.Id, "2025-03-10");
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(before), System.Text.Json.JsonSerializer.Serialize(after));
        Assert.Equal(new CollectionTotals(1, 300, 0, 0, 300), after.Totals);

        var reversalDay = DateOnly.FromDateTime(reversal.ReversedAt.ToOffset(TimeSpan.FromHours(6)).DateTime).ToString("yyyy-MM-dd");
        var today = await _client.GetCollectionsAsync(branch.Id, reversalDay);
        var row = Assert.Single(today.Reversals);
        Assert.Equal(reversal.ReceiptNo, row.ReceiptNo);
        Assert.Equal(old.ReceiptNo, row.PaymentReceiptNo);
        Assert.Equal(300, row.Amount);
        Assert.Equal("Wrong amount", row.Reason);
        Assert.Equal(student.Id, row.StudentId);
        Assert.Equal(new CollectionTotals(0, 0, 1, 300, -300), today.Totals);
    }

    [Fact]
    public async Task Payment_AtAnotherBranchCounter_IsReportedUnderCashierBranch()
    {
        var admission = await _client.NewBranchAsync("Admit");
        var cashier = await _client.NewBranchAsync("Cashier");
        var student = await _client.NewStudentWithPayableAsync(admission, 10000);

        var payment = await _client.PayOkAsync(student.Id, cashier.Id, 700, DateTimeOffset.Parse("2025-04-01T04:00:00Z"));
        Assert.StartsWith(cashier.Code.ToString("D3"), payment.ReceiptNo);

        var cashierReport = await _client.GetCollectionsAsync(cashier.Id, "2025-04-01");
        var admissionReport = await _client.GetCollectionsAsync(admission.Id, "2025-04-01");

        Assert.Equal([payment.ReceiptNo], cashierReport.Payments.Select(p => p.ReceiptNo));
        Assert.Empty(admissionReport.Payments);

        var reversal = await (await _client.ReverseAsync(payment.Id)).ReadOkAsync<ReversalResponse>(HttpStatusCode.Created);
        Assert.Equal(cashier.Id, reversal.Branch.Id);
        var reversalDay = DateOnly.FromDateTime(reversal.ReversedAt.ToOffset(TimeSpan.FromHours(6)).DateTime).ToString("yyyy-MM-dd");
        Assert.Single((await _client.GetCollectionsAsync(cashier.Id, reversalDay)).Reversals);
        Assert.Empty((await _client.GetCollectionsAsync(admission.Id, reversalDay)).Reversals);
    }

    [Fact]
    public async Task FutureReceivedAt_Returns422_AndEmptyDayReportsZeroes()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 10000);

        var response = await _client.PayAsync(student.Id, branch.Id, 100, receivedAt: DateTimeOffset.UtcNow.AddHours(1));
        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "FUTURE_RECEIVED_AT");
        Assert.Empty((await _client.GetStudentAsync(student.Id)).Payments);

        var report = await _client.GetCollectionsAsync(branch.Id, "2025-01-01");
        Assert.Equal(new CollectionTotals(0, 0, 0, 0, 0), report.Totals);
    }
}
