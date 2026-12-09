using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace StudentFeeLedger.Api.Infrastructure.Persistence;

public static class RawSql
{
    public static PostgresException? AsPostgres(Exception ex) =>
        ex as PostgresException ?? ex.InnerException as PostgresException;

    /// <summary>Runs a statement on the context's current connection/transaction and returns the first column of the first row.</summary>
    public static async Task<T?> ScalarAsync<T>(this DbContext context, string sql, CancellationToken cancellationToken, params object[] args)
    {
        var connection = (NpgsqlConnection)context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var cmd = connection.CreateCommand();
        cmd.Transaction = context.Database.CurrentTransaction?.GetDbTransaction() as NpgsqlTransaction;
        cmd.CommandText = sql;
        for (var i = 0; i < args.Length; i++)
        {
            cmd.Parameters.Add(new NpgsqlParameter($"p{i}", args[i]));
        }

        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull ? default : (T)result;
    }
}
