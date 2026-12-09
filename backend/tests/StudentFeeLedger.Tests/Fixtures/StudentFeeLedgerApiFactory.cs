using System.Net.Sockets;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace StudentFeeLedger.Tests.Fixtures;

public class StudentFeeLedgerApiFactory : WebApplicationFactory<Program>
{
    // One throw-away database per test run: the ledger is append-only (rows cannot be cleaned up) and
    // branch codes are capped at 999, so a long-lived database would eventually run out of codes.
    public static readonly string ResolvedConnectionString = CreateRunDatabase();

    protected virtual string RedisConnectionString => string.Empty;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = ResolvedConnectionString,
                ["REDIS_CONNECTION_STRING"] = RedisConnectionString,
                ["SEED_DEMO_DATA"] = "false"
            });
        });
    }

    private static string CreateRunDatabase()
    {
        var baseConnection = new NpgsqlConnectionStringBuilder(ResolveConnectionString());
        var databaseName = $"student_fee_ledger_test_{Guid.NewGuid():N}";

        var admin = new NpgsqlConnectionStringBuilder(baseConnection.ConnectionString) { Database = "postgres", Pooling = false };
        using (var connection = new NpgsqlConnection(admin.ConnectionString))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{databaseName}\"";
            cmd.ExecuteNonQuery();
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                NpgsqlConnection.ClearAllPools();
                using var connection = new NpgsqlConnection(admin.ConnectionString);
                connection.Open();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE)";
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // best effort: a leftover test database is harmless
            }
        };

        baseConnection.Database = databaseName;
        return baseConnection.ConnectionString;
    }

    private static string ResolveConnectionString()
    {
        var envConn = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? Environment.GetEnvironmentVariable("TEST_CONNECTION_STRING");

        if (!string.IsNullOrWhiteSpace(envConn))
        {
            return WithTimeouts(envConn);
        }

        // Try Docker container IP on host if reachable
        foreach (var ip in new[] { "172.18.0.1", "172.18.0.2", "172.18.0.3", "172.18.0.4", "172.17.0.1", "172.17.0.2", "172.17.0.3", "172.17.0.4", "172.19.0.1", "172.19.0.2", "172.19.0.3", "172.19.0.4", "172.20.0.1", "172.20.0.2", "172.20.0.3", "172.20.0.4" })
        {
            if (CanConnectToPort(ip, 5432))
            {
                return WithTimeouts($"Host={ip};Port=5432;Database=student_fee_ledger;Username=postgres;Password=postgres;Include Error Detail=true;");
            }
        }

        // Fallback to localhost:5432
        return WithTimeouts("Host=localhost;Port=5432;Database=student_fee_ledger;Username=postgres;Password=postgres;Include Error Detail=true;");
    }

    private static string WithTimeouts(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            MaxPoolSize = 100,
            Timeout = 120,
            CommandTimeout = 120
        };
        return builder.ConnectionString;
    }

    private static bool CanConnectToPort(string host, int port)
    {
        try
        {
            using var tcpClient = new TcpClient();
            var connectResult = tcpClient.BeginConnect(host, port, null, null);
            var completed = connectResult.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(500));
            if (!completed)
            {
                return false;
            }
            tcpClient.EndConnect(connectResult);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

public class UnreachableRedisApiFactory : StudentFeeLedgerApiFactory
{
    protected override string RedisConnectionString => "127.0.0.1:1";
}
