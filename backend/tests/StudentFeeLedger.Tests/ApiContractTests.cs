using System.Net;
using System.Net.Http.Json;
using Npgsql;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

public class ApiContractTests : IClassFixture<StudentFeeLedgerApiFactory>
{
    private readonly HttpClient _client;

    public ApiContractTests(StudentFeeLedgerApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    // ---- health / swagger -------------------------------------------------

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/swagger/v1/swagger.json")]
    public async Task InfrastructureEndpoints_ReturnOk(string path)
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(path)).StatusCode);
    }

    // ---- branches ---------------------------------------------------------

    [Fact]
    public async Task Branch_Create_AssignsCodeAndRejectsDuplicateNames()
    {
        var name = $"Dup-{Guid.NewGuid():N}";
        var created = await (await _client.PostAsJsonAsync("/branches", new { name = $"  {name}  " })).ReadOkAsync<BranchResponse>(HttpStatusCode.Created);

        Assert.Equal(name, created.Name);
        Assert.InRange((int)created.Code, 1, 999);

        await (await _client.PostAsJsonAsync("/branches", new { name })).AssertProblemAsync(HttpStatusCode.Conflict, "BRANCH_NAME_EXISTS");
        await (await _client.PostAsJsonAsync("/branches", new { name = name.ToUpperInvariant() })).AssertProblemAsync(HttpStatusCode.Conflict, "BRANCH_NAME_EXISTS");
    }

    [Fact]
    public async Task Branch_ParallelCreation_AssignsUniqueCodes()
    {
        var created = await Task.WhenAll(Enumerable.Range(0, 25).Select(async _ =>
        {
            await Task.Yield();
            return await _client.NewBranchAsync("Par");
        }));

        Assert.Equal(25, created.Select(b => b.Code).Distinct().Count());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"name\":\"   \"}")]
    [InlineData("{\"name\":null}")]
    public async Task Branch_Create_InvalidName_Returns400(string json)
    {
        var response = await _client.PostAsync("/branches", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_BRANCH_DATA");
    }

    [Fact]
    public async Task Branch_Create_MalformedJson_Returns400()
    {
        var response = await _client.PostAsync("/branches", new StringContent("{not json", System.Text.Encoding.UTF8, "application/json"));
        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "BAD_REQUEST");
    }

    // ---- programs / courses ----------------------------------------------

    [Fact]
    public async Task Program_Create_ReturnsCoursesInEnteredOrder()
    {
        var response = await _client.PostAsJsonAsync("/programs", new
        {
            name = $"P-{Guid.NewGuid():N}",
            courses = new[] { new { name = "Frontend", fee = 12000 }, new { name = "Backend", fee = 18000 }, new { name = "Database", fee = 9500 } }
        });
        var program = await response.ReadOkAsync<ProgramResponse>(HttpStatusCode.Created);

        Assert.Equal(["Frontend", "Backend", "Database"], program.Courses.Select(c => c.Name));
        Assert.Equal([12000L, 18000L, 9500L], program.Courses.Select(c => c.CurrentFee));
    }

    [Theory]
    [InlineData("{\"name\":\"X\",\"courses\":[]}")]
    [InlineData("{\"name\":\"X\"}")]
    [InlineData("{\"name\":\"\",\"courses\":[{\"name\":\"A\",\"fee\":10}]}")]
    [InlineData("{\"name\":\"X\",\"courses\":[{\"name\":\"A\",\"fee\":0}]}")]
    [InlineData("{\"name\":\"X\",\"courses\":[{\"name\":\"A\",\"fee\":-5}]}")]
    [InlineData("{\"name\":\"X\",\"courses\":[{\"name\":\"\",\"fee\":5}]}")]
    [InlineData("{\"name\":\"X\",\"courses\":[{\"name\":\"A\",\"fee\":5},{\"name\":\" a \",\"fee\":6}]}")]
    public async Task Program_Create_Invalid_Returns400(string json)
    {
        var response = await _client.PostAsync("/programs", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_PROGRAM_DATA");
    }

    [Fact]
    public async Task Program_Create_FractionalFee_Returns400()
    {
        var response = await _client.PostAsync("/programs",
            new StringContent("{\"name\":\"X\",\"courses\":[{\"name\":\"A\",\"fee\":10.5}]}", System.Text.Encoding.UTF8, "application/json"));
        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "BAD_REQUEST");
    }

    [Fact]
    public async Task Course_Patch_ValidatesAndReports404()
    {
        var program = await _client.NewProgramAsync(1000);
        var id = program.Courses[0].Id;

        await (await _client.PatchAsJsonAsync($"/courses/{id}", new { fee = 0 })).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_COURSE_DATA");
        await (await _client.PatchAsJsonAsync($"/courses/{Guid.NewGuid()}", new { fee = 10 })).AssertProblemAsync(HttpStatusCode.NotFound, "COURSE_NOT_FOUND");
        await (await _client.PatchAsJsonAsync("/courses/not-a-guid", new { fee = 10 })).AssertProblemAsync(HttpStatusCode.NotFound, "COURSE_NOT_FOUND");
    }

    // ---- students ---------------------------------------------------------

    [Fact]
    public async Task Student_Admission_ReturnsCourseWiseBreakdown()
    {
        var branch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(10000, 5000);
        var chosen = new[] { program.Courses[1].Id };

        var student = await _client.NewStudentAsync(branch, program, 50, chosen);

        Assert.Equal(branch.Id, student.Branch.Id);
        Assert.Equal(program.Id, student.Program.Id);
        var course = Assert.Single(student.Courses);
        Assert.Equal(new StudentCourseResponse(chosen[0], "C2", 5000, 2500, 2500), course);
        Assert.Equal(new StudentTotals(5000, 50, 2500, 2500, 0, 2500), student.Totals);
        Assert.Empty(student.Payments);
    }

    [Fact]
    public async Task Student_Admission_HalfRupeeDiscountRoundsUp()
    {
        var branch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(175);

        var student = await _client.NewStudentAsync(branch, program, 50);

        Assert.Equal(88, student.Totals.DiscountAmount);
        Assert.Equal(87, student.Totals.TotalPayable);
    }

    [Fact]
    public async Task Student_Admission_ValidationAndLookupErrors()
    {
        var branch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(1000, 2000);
        var otherProgram = await _client.NewProgramAsync(500);
        var ids = program.Courses.Select(c => c.Id).ToArray();

        Task<HttpResponseMessage> Post(object? name = null, object? mobile = null, Guid? branchId = null, Guid? programId = null, object? courseIds = null, object? pct = null) =>
            _client.PostAsJsonAsync("/students", new
            {
                name = name ?? "Karim",
                mobile = mobile ?? "01711111111",
                branchId = branchId ?? branch.Id,
                programId = programId ?? program.Id,
                courseIds = courseIds ?? ids,
                discountPercent = pct ?? 0
            });

        await (await Post(name: "  ")).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_STUDENT_DATA");
        await (await Post(mobile: "abc")).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_STUDENT_DATA");
        await (await Post(courseIds: Array.Empty<Guid>())).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_STUDENT_DATA");
        await (await Post(courseIds: new[] { ids[0], ids[0] })).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_STUDENT_DATA");
        await (await Post(pct: 12.345m)).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_DISCOUNT_PERCENT");
        await (await Post(pct: -1)).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_DISCOUNT_PERCENT");
        await (await Post(pct: 100.01m)).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_DISCOUNT_PERCENT");
        await (await Post(branchId: Guid.NewGuid())).AssertProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
        await (await Post(programId: Guid.NewGuid())).AssertProblemAsync(HttpStatusCode.NotFound, "PROGRAM_NOT_FOUND");
        await (await Post(courseIds: new[] { ids[0], Guid.NewGuid() })).AssertProblemAsync(HttpStatusCode.NotFound, "COURSE_NOT_FOUND");
        await (await Post(courseIds: new[] { ids[0], otherProgram.Courses[0].Id })).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "COURSE_NOT_IN_PROGRAM");
    }

    [Fact]
    public async Task Student_Admission_FullDiscountAndZeroDiscountBoundaries()
    {
        var branch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(1000);

        var free = await _client.NewStudentAsync(branch, program, 100);
        var full = await _client.NewStudentAsync(branch, program, 0);

        Assert.Equal(0, free.Totals.TotalPayable);
        Assert.Equal(1000, full.Totals.TotalPayable);
        await (await _client.PayAsync(free.Id, branch.Id, 1)).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "AMOUNT_EXCEEDS_DUE");
    }

    [Fact]
    public async Task Student_NotFound_Returns404()
    {
        await (await _client.GetAsync($"/students/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "STUDENT_NOT_FOUND");
        await (await _client.GetAsync("/students/nope")).AssertProblemAsync(HttpStatusCode.NotFound, "STUDENT_NOT_FOUND");
    }

    [Fact]
    public async Task Students_List_SearchesByNameAndMobile_WithDueTotals()
    {
        var branch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(1000);
        var tag = Guid.NewGuid().ToString("N")[..10];
        var mobile = $"018{Random.Shared.Next(10000000, 99999999)}";

        var response = await _client.PostAsJsonAsync("/students", new
        {
            name = $"Nusrat-{tag}",
            mobile,
            branchId = branch.Id,
            programId = program.Id,
            courseIds = program.Courses.Select(c => c.Id),
            discountPercent = 10
        });
        var student = await response.ReadOkAsync<StudentDetailResponse>(HttpStatusCode.Created);
        await _client.PayOkAsync(student.Id, branch.Id, 300);
        var reversed = await _client.PayOkAsync(student.Id, branch.Id, 100);
        (await _client.ReverseAsync(reversed.Id)).EnsureSuccessStatusCode();

        var byName = await (await _client.GetAsync($"/students?search={tag.ToUpperInvariant()}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        var byMobile = await (await _client.GetAsync($"/students?search={mobile[3..]}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        var none = await (await _client.GetAsync($"/students?search=zz{tag}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);

        var item = Assert.Single(byName);
        Assert.Equal(student.Id, item.Id);
        Assert.Equal(program.Name, item.Program.Name);
        Assert.Equal(900, item.TotalPayable);
        Assert.Equal(300, item.TotalPaid);
        Assert.Equal(600, item.Due);
        Assert.Contains(byMobile, s => s.Id == student.Id);
        Assert.Empty(none);

        var byBranch = await (await _client.GetAsync($"/students?branchId={branch.Id}&limit=5")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.Contains(byBranch, s => s.Id == student.Id);
        await (await _client.GetAsync("/students?limit=0")).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_LIMIT");
    }

    [Fact]
    public async Task Students_Search_TreatsWildcardsLiterally()
    {
        var all = await (await _client.GetAsync("/students?search=%25")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.All(all, s => Assert.Contains("%", s.Name + s.Mobile));
    }

    [Fact]
    public async Task Students_List_FiltersByNameMobileBranchAndProgram_AndCombined()
    {
        var branch = await _client.NewBranchAsync();
        var otherBranch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(1000);
        var otherProgram = await _client.NewProgramAsync(1000);
        var tag = Guid.NewGuid().ToString("N")[..10];
        var mobile = $"019{Random.Shared.Next(10000000, 99999999)}";

        var student = await (await _client.PostAsJsonAsync("/students", new
        {
            name = $"Filter-{tag}",
            mobile,
            branchId = branch.Id,
            programId = program.Id,
            courseIds = program.Courses.Select(c => c.Id),
            discountPercent = 0
        })).ReadOkAsync<StudentDetailResponse>(HttpStatusCode.Created);

        var byName = await (await _client.GetAsync($"/students?name={tag.ToUpperInvariant()}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.Contains(byName, s => s.Id == student.Id);
        var byNameMobileFragment = await (await _client.GetAsync($"/students?name={mobile[3..]}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.DoesNotContain(byNameMobileFragment, s => s.Id == student.Id);

        var byMobile = await (await _client.GetAsync($"/students?mobile={mobile[3..]}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.Contains(byMobile, s => s.Id == student.Id);
        var byMobileNameFragment = await (await _client.GetAsync($"/students?mobile={tag}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.DoesNotContain(byMobileNameFragment, s => s.Id == student.Id);

        var byProgram = await (await _client.GetAsync($"/students?programId={program.Id}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.Contains(byProgram, s => s.Id == student.Id);
        var byOtherProgram = await (await _client.GetAsync($"/students?programId={otherProgram.Id}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.Empty(byOtherProgram);

        var combined = await (await _client.GetAsync($"/students?name={tag}&mobile={mobile}&branchId={branch.Id}&programId={program.Id}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.Single(combined, s => s.Id == student.Id);
        var combinedMismatch = await (await _client.GetAsync($"/students?name={tag}&mobile={mobile}&branchId={otherBranch.Id}&programId={program.Id}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.Empty(combinedMismatch);

        var searchAndNameMismatch = await (await _client.GetAsync($"/students?search={tag}&name=zz{tag}")).ReadOkAsync<List<StudentListItem>>(HttpStatusCode.OK);
        Assert.Empty(searchAndNameMismatch);

        await (await _client.GetAsync("/students?programId=nope")).AssertProblemAsync(HttpStatusCode.NotFound, "PROGRAM_NOT_FOUND");
    }

    [Fact]
    public async Task StudentDetail_ListsPaymentsNewestFirst_WithReversalInfo()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);
        var older = await _client.PayOkAsync(student.Id, branch.Id, 100, DateTimeOffset.UtcNow.AddDays(-2));
        var newer = await _client.PayOkAsync(student.Id, branch.Id, 200, DateTimeOffset.UtcNow.AddDays(-1));
        var reversal = await (await _client.ReverseAsync(older.Id, "Duplicate entry")).ReadOkAsync<ReversalResponse>(HttpStatusCode.Created);

        var detail = await _client.GetStudentAsync(student.Id);

        Assert.Equal([newer.Id, older.Id], detail.Payments.Select(p => p.Id));
        Assert.Null(detail.Payments[0].Reversal);
        Assert.Equal(reversal.ReceiptNo, detail.Payments[1].Reversal!.ReceiptNo);
        Assert.NotEqual(older.ReceiptNo, detail.Payments[1].Reversal!.ReceiptNo);
        Assert.Equal("Duplicate entry", detail.Payments[1].Reversal!.Reason);
        Assert.Equal(branch.Id, detail.Payments[1].Reversal!.Branch.Id);
        Assert.Equal(new StudentTotals(1000, 0, 0, 1000, 200, 800), detail.Totals);
    }

    // ---- payments / reversals ---------------------------------------------

    [Fact]
    public async Task Payment_Create_ReturnsReceiptAndTotals()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);

        var payment = await _client.PayOkAsync(student.Id, branch.Id, 250);

        Assert.Equal(student.Id, payment.StudentId);
        Assert.Equal(250, payment.Amount);
        Assert.Equal(new PaymentTotals(1000, 250, 750), payment.Totals);
        Assert.Equal(branch.Id, payment.Branch.Id);
        Assert.Equal(TimeSpan.Zero, payment.ReceivedAt.Offset);
        Assert.False(payment.Replayed);
    }

    [Fact]
    public async Task Payment_ValidationAndLookupErrors()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);

        await (await _client.PayAsync(student.Id, branch.Id, 0)).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_PAYMENT_DATA");
        await (await _client.PayAsync(student.Id, branch.Id, -5)).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_PAYMENT_DATA");
        await (await _client.PayAsync(student.Id, Guid.Empty, 5)).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_PAYMENT_DATA");
        await (await _client.PayAsync(student.Id, Guid.NewGuid(), 5)).AssertProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
        await (await _client.PayAsync(Guid.NewGuid(), branch.Id, 5)).AssertProblemAsync(HttpStatusCode.NotFound, "STUDENT_NOT_FOUND");

        var request = new HttpRequestMessage(HttpMethod.Post, $"/students/{student.Id}/payments")
        {
            Content = new StringContent($"{{\"branchId\":\"{branch.Id}\",\"amount\":10.5}}", System.Text.Encoding.UTF8, "application/json")
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        await (await _client.SendAsync(request)).AssertProblemAsync(HttpStatusCode.BadRequest, "BAD_REQUEST");

        var over = await _client.PayAsync(student.Id, branch.Id, 1001);
        await over.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "AMOUNT_EXCEEDS_DUE");
        Assert.Contains("1000", (await over.ReadProblemDetailsAsync())!.Detail);
    }

    [Fact]
    public async Task Reversal_NotFound_Returns404()
    {
        await (await _client.ReverseAsync(Guid.NewGuid())).AssertProblemAsync(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND");
        await (await _client.PostAsJsonAsync("/payments/nope/reversal", new { reason = "x" })).AssertProblemAsync(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND");
    }

    [Fact]
    public async Task Reversal_MakesRoomForANewPayment()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 500);
        var full = await _client.PayOkAsync(student.Id, branch.Id, 500);

        await (await _client.PayAsync(student.Id, branch.Id, 1)).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "AMOUNT_EXCEEDS_DUE");
        (await _client.ReverseAsync(full.Id)).EnsureSuccessStatusCode();

        var again = await _client.PayOkAsync(student.Id, branch.Id, 500);
        Assert.Equal(0, again.Totals.Due);
    }

    // ---- reports ----------------------------------------------------------

    [Theory]
    [InlineData("")]
    [InlineData("?date=")]
    [InlineData("?date=2025-13-40")]
    [InlineData("?date=10-03-2025")]
    [InlineData("?date=2025-3-1")]
    [InlineData("?date=banana")]
    public async Task Collections_BadOrMissingDate_Returns400(string query)
    {
        var branch = await _client.NewBranchAsync();
        await (await _client.GetAsync($"/branches/{branch.Id}/collections{query}")).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_DATE");
    }

    [Fact]
    public async Task Reports_UnknownBranch_Returns404()
    {
        await (await _client.GetAsync($"/branches/{Guid.NewGuid()}/collections?date=2025-01-01")).AssertProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
        await (await _client.GetAsync("/branches/nope/collections?date=2025-01-01")).AssertProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
        await (await _client.GetAsync($"/branches/{Guid.NewGuid()}/due-report")).AssertProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
    }

    [Fact]
    public async Task DueReport_SumsOutstandingDuePerProgram_ForAdmissionBranchOnly()
    {
        var branch = await _client.NewBranchAsync();
        var elsewhere = await _client.NewBranchAsync();
        var web = await _client.NewProgramAsync(1000, 500);
        var data = await _client.NewProgramAsync(2000);

        var s1 = await _client.NewStudentAsync(branch, web);            // payable 1500
        var s2 = await _client.NewStudentAsync(branch, web, 10);        // payable 1350
        var s3 = await _client.NewStudentAsync(branch, data);           // payable 2000
        await _client.NewStudentAsync(elsewhere, data);                 // other branch, ignored

        await _client.PayOkAsync(s1.Id, branch.Id, 500);
        await _client.PayOkAsync(s2.Id, elsewhere.Id, 350);             // paid at another counter still reduces due
        var undone = await _client.PayOkAsync(s3.Id, branch.Id, 700);
        (await _client.ReverseAsync(undone.Id)).EnsureSuccessStatusCode();

        var report = await (await _client.GetAsync($"/branches/{branch.Id}/due-report")).ReadOkAsync<DueReportResponse>(HttpStatusCode.OK);

        Assert.Equal(branch.Id, report.Branch.Id);
        var webRow = report.Programs.Single(p => p.ProgramId == web.Id);
        Assert.Equal(new DueReportProgramRow(web.Id, web.Name, 2, 2850, 850, 2000), webRow);
        var dataRow = report.Programs.Single(p => p.ProgramId == data.Id);
        Assert.Equal(new DueReportProgramRow(data.Id, data.Name, 1, 2000, 0, 2000), dataRow);
        Assert.Equal(new DueReportTotals(3, 4850, 850, 4000), report.Totals);
    }

    // ---- ledger integrity -------------------------------------------------

    [Fact]
    public async Task Ledger_IsAppendOnlyAtTheDatabaseLevel()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 500);
        var payment = await _client.PayOkAsync(student.Id, branch.Id, 100);
        (await _client.ReverseAsync(payment.Id)).EnsureSuccessStatusCode();

        await using var connection = new NpgsqlConnection(StudentFeeLedgerApiFactory.ResolvedConnectionString);
        await connection.OpenAsync();

        foreach (var sql in new[]
        {
            $"UPDATE payments SET amount = 1 WHERE id = '{payment.Id}'",
            $"DELETE FROM payments WHERE id = '{payment.Id}'",
            $"UPDATE payment_reversals SET reason = 'x' WHERE payment_id = '{payment.Id}'",
            $"DELETE FROM payment_reversals WHERE payment_id = '{payment.Id}'"
        })
        {
            await using var cmd = new NpgsqlCommand(sql, connection);
            var ex = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());
            Assert.Contains("append-only", ex.MessageText);
        }
    }
}
