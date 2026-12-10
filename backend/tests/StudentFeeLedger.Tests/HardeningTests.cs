using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Infrastructure.Caching;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

public class HardeningTests : IClassFixture<StudentFeeLedgerApiFactory>
{
    private readonly HttpClient _client;

    public HardeningTests(StudentFeeLedgerApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public void SplitDiscount_HugeFeesManyCourses_StillSumsExactly()
    {
        var fees = Enumerable.Repeat(100_000_000L, 100).ToList();
        var discount = FeeCalculator.Discount(fees.Sum(), 99.99m);

        var shares = FeeCalculator.SplitDiscount(fees, discount);

        Assert.Equal(discount, shares.Sum());
        Assert.All(shares, s => Assert.InRange(s, 0, 100_000_000));
    }

    [Fact]
    public async Task Program_With101Courses_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/programs", new
        {
            name = $"Big-{Guid.NewGuid():N}",
            courses = Enumerable.Range(1, 101).Select(i => new { name = $"C{i}", fee = 1000 })
        });
        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_PROGRAM_DATA");
    }

    [Fact]
    public async Task Admission_With101Courses_Returns400()
    {
        var branch = await _client.NewBranchAsync();
        var program = await _client.NewProgramAsync(1000);
        var response = await _client.PostAsJsonAsync("/students", new
        {
            name = "Too Many",
            mobile = "01712345678",
            branchId = branch.Id,
            programId = program.Id,
            courseIds = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()),
            discountPercent = 0
        });
        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_STUDENT_DATA");
    }

    [Fact]
    public async Task Program_With100Courses_IsAccepted()
    {
        var program = await _client.NewProgramAsync(Enumerable.Repeat(1000L, 100).ToArray());
        Assert.Equal(100, program.Courses.Count);
    }

    [Fact]
    public async Task StudentSearch_Over100Chars_Returns400()
    {
        await (await _client.GetAsync($"/students?search={new string('a', 101)}")).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_SEARCH");
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/students?search={new string('a', 100)}")).StatusCode);
        await (await _client.GetAsync($"/students?name={new string('a', 101)}")).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_SEARCH");
        await (await _client.GetAsync($"/students?mobile={new string('a', 101)}")).AssertProblemAsync(HttpStatusCode.BadRequest, "INVALID_SEARCH");
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/students?name=%20%20")).StatusCode);
    }

    [Fact]
    public async Task BadHttpRequest_DoesNotEchoParserMessage()
    {
        var student = await _client.NewStudentWithPayableAsync(await _client.NewBranchAsync(), 1000);
        var request = new HttpRequestMessage(HttpMethod.Post, $"/students/{student.Id}/payments")
        {
            Content = new StringContent("{ not json", System.Text.Encoding.UTF8, "application/json")
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var response = await _client.SendAsync(request);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "BAD_REQUEST");
        Assert.Equal("The request could not be parsed.", (await response.ReadProblemDetailsAsync())!.Detail);
    }

    [Fact]
    public async Task Replay_WithDifferentReceivedAt_Returns422_ButOmittedReceivedAtReplays()
    {
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);
        var at = DateTimeOffset.Parse("2025-03-10T05:00:00Z");
        var key = Guid.NewGuid().ToString();

        (await _client.PayAsync(student.Id, branch.Id, 100, key, at)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await _client.PayAsync(student.Id, branch.Id, 100, key, at)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PayAsync(student.Id, branch.Id, 100, key)).StatusCode);
        await (await _client.PayAsync(student.Id, branch.Id, 100, key, at.AddMinutes(1)))
            .AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");
    }

    [Fact]
    public async Task Ledger_BlocksTruncate()
    {
        await using var connection = new NpgsqlConnection(StudentFeeLedgerApiFactory.ResolvedConnectionString);
        await connection.OpenAsync();

        foreach (var table in new[] { "payment_reversals", "payments, payment_reversals" }) // plain TRUNCATE payments is already stopped by the FK
        {
            await using var cmd = new NpgsqlCommand($"TRUNCATE {table}", connection);
            var ex = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());
            Assert.Contains("append-only", ex.MessageText);
        }
    }

    [Fact]
    public async Task MultipleInstances_OnOneDatabase_StayConsistent()
    {
        await using var second = new StudentFeeLedgerApiFactory();
        var clients = new[] { _client, second.CreateClient() };
        var branch = await _client.NewBranchAsync();
        var student = await _client.NewStudentWithPayableAsync(branch, 1000);

        var seeded = new List<PaymentResponse>();
        for (var i = 0; i < 5; i++)
        {
            seeded.Add(await clients[i % 2].PayOkAsync(student.Id, branch.Id, 20));
        }

        var payments = Enumerable.Range(0, 60).Select(i => Task.Run(() => clients[i % 2].PayAsync(student.Id, branch.Id, 25))).ToList();
        var reversals = seeded.Select((p, i) => Task.Run(() => clients[(i + 1) % 2].ReverseAsync(p.Id))).ToList();
        await Task.WhenAll(payments.Cast<Task>().Concat(reversals));

        Assert.All(reversals, r => Assert.Equal(HttpStatusCode.Created, r.Result.StatusCode));
        foreach (var rejected in payments.Select(p => p.Result).Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await rejected.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "AMOUNT_EXCEEDS_DUE");
        }

        var detail = await _client.GetStudentAsync(student.Id);
        var active = detail.Payments.Where(p => p.Reversal is null).Sum(p => p.Amount);
        Assert.InRange(active, 0, 1000);
        Assert.Equal(active, detail.Totals.TotalPaid);
        Assert.Equal(1000 - active, detail.Totals.Due);
        var seqs = detail.Payments.Select(p => long.Parse(p.ReceiptNo[3..]))
            .Concat(detail.Payments.Where(p => p.Reversal?.ReceiptNo is not null).Select(p => long.Parse(p.Reversal!.ReceiptNo![3..])))
            .Order().ToList();
        Assert.Equal(Enumerable.Range(1, seqs.Count).Select(n => (long)n), seqs);
    }

    [Fact]
    public async Task CatalogCache_LostInvalidation_NeverServesStaleAfterRedisRecovers()
    {
        var redis = new FlakyCache();
        var cache = new CatalogCache(redis, NullLogger<CatalogCache>.Instance);
        const string key = "k";

        Assert.Equal("v1", await cache.GetOrCreateAsync(key, () => Task.FromResult("v1"), default));
        Assert.Equal("v1", await cache.GetOrCreateAsync(key, () => Task.FromResult("v2"), default));

        redis.Down = true;
        await cache.InvalidateAsync(key); // fails, pauses the cache for a full TTL
        redis.Down = false;

        Assert.Equal("v2", await cache.GetOrCreateAsync(key, () => Task.FromResult("v2"), default));
        var attempts = redis.Calls;
        await cache.InvalidateAsync(key); // suspended: no Redis round-trip at all
        Assert.Equal(attempts, redis.Calls);
    }

    private sealed class FlakyCache : IDistributedCache
    {
        private readonly Dictionary<string, byte[]> _data = [];
        public bool Down { get; set; }
        public int Calls { get; private set; }

        private void Touch()
        {
            Calls++;
            if (Down) throw new InvalidOperationException("redis down");
        }

        public byte[]? Get(string key) { Touch(); return _data.GetValueOrDefault(key); }
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Get(key));
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) { Touch(); _data[key] = value; }
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) { Set(key, value, options); return Task.CompletedTask; }
        public void Refresh(string key) => Touch();
        public Task RefreshAsync(string key, CancellationToken token = default) { Refresh(key); return Task.CompletedTask; }
        public void Remove(string key) { Touch(); _data.Remove(key); }
        public Task RemoveAsync(string key, CancellationToken token = default) { Remove(key); return Task.CompletedTask; }
    }
}
