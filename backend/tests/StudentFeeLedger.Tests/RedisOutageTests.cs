using System.Diagnostics;
using System.Net;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

public class RedisOutageTests : IClassFixture<UnreachableRedisApiFactory>
{
    private readonly HttpClient _client;

    public RedisOutageTests(UnreachableRedisApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task UnreachableRedis_AppStaysReadyAndServesFromDatabase()
    {
        var stopwatch = Stopwatch.StartNew();

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/ready")).StatusCode);

        var branch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(1000);
        var branches = await (await _client.GetAsync("/branches")).ReadOkAsync<List<BranchResponse>>(HttpStatusCode.OK);
        var programs = await (await _client.GetAsync("/programs")).ReadOkAsync<List<ProgramResponse>>(HttpStatusCode.OK);

        Assert.Contains(branches, b => b.Id == branch.Id);
        Assert.Contains(programs, p => p.Id == program.Id);

        var student = await _client.NewStudentAsync(branch, program);
        await _client.PayOkAsync(student.Id, branch.Id, 100);
        Assert.Equal(900, (await _client.GetStudentAsync(student.Id)).Totals.Due);

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(30), $"Took {stopwatch.Elapsed}");
    }
}
