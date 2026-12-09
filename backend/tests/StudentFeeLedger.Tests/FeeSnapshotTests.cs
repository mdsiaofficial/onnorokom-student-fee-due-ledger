using System.Net;
using System.Net.Http.Json;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

public class FeeSnapshotTests : IClassFixture<StudentFeeLedgerApiFactory>
{
    private readonly HttpClient _client;

    public FeeSnapshotTests(StudentFeeLedgerApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CourseFeeChange_DoesNotAffectExistingStudent_ButAppliesToNewOnes()
    {
        var branch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(10000, 5000);
        var old = await _client.NewStudentAsync(branch, program, 15);
        await _client.PayOkAsync(old.Id, branch.Id, 1000);

        Assert.Equal(new StudentTotals(15000, 15, 2250, 12750, 0, 12750), old.Totals);

        var patch = await _client.PatchAsJsonAsync($"/courses/{program.Courses[0].Id}", new { fee = 20000 });
        var course = await patch.ReadOkAsync<CourseResponse>(HttpStatusCode.OK);
        Assert.Equal(20000, course.CurrentFee);

        var after = await _client.GetStudentAsync(old.Id);
        Assert.Equal(new StudentTotals(15000, 15, 2250, 12750, 1000, 11750), after.Totals);
        Assert.Equal(old.Courses.Select(c => c.Fee), after.Courses.Select(c => c.Fee));
        Assert.Equal(old.Courses.Select(c => c.DiscountShare), after.Courses.Select(c => c.DiscountShare));

        var fresh = await _client.NewStudentAsync(branch, program, 15);
        Assert.Equal(new StudentTotals(25000, 15, 3750, 21250, 0, 21250), fresh.Totals);
    }

    [Fact]
    public async Task ProgramsList_ReflectsNewFee_AfterCacheInvalidation()
    {
        var program = await _client.NewProgramAsync(1000);
        var before = (await (await _client.GetAsync("/programs")).ReadOkAsync<List<ProgramResponse>>(HttpStatusCode.OK))
            .Single(p => p.Id == program.Id);
        Assert.Equal(1000, before.Courses.Single().CurrentFee);

        (await _client.PatchAsJsonAsync($"/courses/{program.Courses[0].Id}", new { fee = 1500 })).EnsureSuccessStatusCode();

        var after = (await (await _client.GetAsync("/programs")).ReadOkAsync<List<ProgramResponse>>(HttpStatusCode.OK))
            .Single(p => p.Id == program.Id);
        Assert.Equal(1500, after.Courses.Single().CurrentFee);
    }

    [Fact]
    public async Task BranchesList_IncludesNewBranch_AfterCacheInvalidation()
    {
        (await _client.GetAsync("/branches")).EnsureSuccessStatusCode();
        var branch = await _client.NewBranchAsync();

        var list = await (await _client.GetAsync("/branches")).ReadOkAsync<List<BranchResponse>>(HttpStatusCode.OK);

        Assert.Contains(list, b => b.Id == branch.Id && b.Code == branch.Code);
        Assert.Equal(list.OrderBy(b => b.Name, StringComparer.Ordinal).Select(b => b.Id), list.Select(b => b.Id));
    }

    [Fact]
    public async Task Admission_SplitsDiscountAcrossCourses_SummingToTotalDiscount()
    {
        var branch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(100, 200, 300);

        var student = await _client.NewStudentAsync(branch, program, 16.67m);

        // 600 * 16.67% = 100.02 -> 100
        Assert.Equal(100, student.Totals.DiscountAmount);
        Assert.Equal(100, student.Courses.Sum(c => c.DiscountShare));
        Assert.Equal(500, student.Totals.TotalPayable);
        Assert.Equal(500, student.Courses.Sum(c => c.Payable));
    }
}
