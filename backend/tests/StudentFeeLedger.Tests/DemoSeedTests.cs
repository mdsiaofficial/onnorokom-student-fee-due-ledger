using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using StudentFeeLedger.Api.Infrastructure.Database;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using StudentFeeLedger.Tests.Fixtures;
using Xunit;

namespace StudentFeeLedger.Tests;

// The shared factory database is static per test process (one throw-away DB for the whole run),
// so this test creates its own random database on the same server to get a truly empty one.
public class DemoSeedTests
{
    [Fact]
    public async Task Seed_IsAtomicAndIdempotent()
    {
        var baseBuilder = new NpgsqlConnectionStringBuilder(StudentFeeLedgerApiFactory.ResolvedConnectionString);
        var databaseName = $"student_fee_ledger_seed_test_{Guid.NewGuid():N}";
        var adminConnectionString = new NpgsqlConnectionStringBuilder(baseBuilder.ConnectionString)
        {
            Database = "postgres",
            Pooling = false
        }.ConnectionString;
        var connectionString = new NpgsqlConnectionStringBuilder(baseBuilder.ConnectionString)
        {
            Database = databaseName
        }.ConnectionString;

        try
        {
            await using (var connection = new NpgsqlConnection(adminConnectionString))
            {
                await connection.OpenAsync();
                await using var cmd = connection.CreateCommand();
                cmd.CommandText = $"CREATE DATABASE \"{databaseName}\"";
                await cmd.ExecuteNonQueryAsync();
            }

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention()
                .Options;

            await using (var context = new AppDbContext(options))
            {
                await context.Database.MigrateAsync();
                await DemoDataSeeder.SeedAsync(context, NullLogger.Instance);

                Assert.Equal(6, await context.Branches.CountAsync());
                Assert.Equal(60, await context.Students.CountAsync());
                Assert.Equal(78, await context.Payments.CountAsync());
                Assert.Equal(12, await context.PaymentReversals.CountAsync());

                var reversalReceipts = await context.PaymentReversals
                    .Select(r => r.ReceiptNo).ToListAsync();
                Assert.Equal(12, reversalReceipts.Distinct().Count());
                Assert.All(reversalReceipts, receipt => Assert.False(string.IsNullOrWhiteSpace(receipt)));

                // Dhaka Kamal (scenario #5): the reversed 60% payment, then its reversal.
                var dhaka = await context.Branches.AsNoTracking().SingleAsync(b => b.Name == "Dhaka");
                var kamal = await context.Students.AsNoTracking()
                    .SingleAsync(s => s.BranchId == dhaka.Id && s.Name == "Kamal Hossain");
                var kamalPayments = await context.Payments.AsNoTracking()
                    .Where(p => p.StudentId == kamal.Id).OrderBy(p => p.ReceiptSeq).ToListAsync();
                Assert.Equal("0010000006", kamalPayments[0].ReceiptNo);
                var kamalReversal = await context.PaymentReversals.AsNoTracking()
                    .SingleAsync(r => r.PaymentId == kamalPayments[0].Id);
                Assert.Equal("0010000007", kamalReversal.ReceiptNo);

                // Dhaka Tanvir pays cash at Chattogram, taking that branch's first receipt number.
                var tanvirPayment = await context.Payments.AsNoTracking()
                    .SingleAsync(p => p.Student!.Name == "Tanvir Ahmed" && p.Branch!.Name == "Chattogram" && p.Student.Branch!.Name == "Dhaka");
                Assert.Equal("0020000001", tanvirPayment.ReceiptNo);

                // Second run is a no-op (guard sees branches/programs and skips).
                await DemoDataSeeder.SeedAsync(context, NullLogger.Instance);
                Assert.Equal(6, await context.Branches.CountAsync());
                Assert.Equal(60, await context.Students.CountAsync());
                Assert.Equal(78, await context.Payments.CountAsync());
                Assert.Equal(12, await context.PaymentReversals.CountAsync());
            }
        }
        finally
        {
            try
            {
                NpgsqlConnection.ClearAllPools();
                await using var connection = new NpgsqlConnection(adminConnectionString);
                await connection.OpenAsync();
                await using var cmd = connection.CreateCommand();
                cmd.CommandText = $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE)";
                await cmd.ExecuteNonQueryAsync();
            }
            catch
            {
                // best effort: a leftover seed-test database is harmless
            }
        }
    }
}
