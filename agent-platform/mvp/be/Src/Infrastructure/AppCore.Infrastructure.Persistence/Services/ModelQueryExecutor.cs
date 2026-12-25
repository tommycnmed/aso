using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Services;

public sealed class ModelQueryExecutor(ApplicationDbContext dbContext) : IModelQueryExecutor
{
    private const string QueryCanceledSqlState = "57014";

    public Task<ModelQueryRows> ExecuteAsync(CompiledQuery query, TimeSpan timeout, CancellationToken cancellationToken = default)
        => RunReadOnlyAsync(timeout, async (connection, transaction) =>
        {
            var rows = await ReadRowsAsync(connection, transaction, query.Main, cancellationToken);
            var totalRows = await ReadRowsAsync(connection, transaction, query.Count, cancellationToken);
            long? total = totalRows.Count > 0 && totalRows[0].Length > 0 ? Convert.ToInt64(totalRows[0][0]) : null;
            var comparison = query.Comparison is null
                ? null
                : await ReadRowsAsync(connection, transaction, query.Comparison, cancellationToken);
            return new ModelQueryRows(rows, total, comparison);
        }, cancellationToken);

    public Task<List<object?[]>> ExecuteStatementAsync(CompiledStatement statement, TimeSpan timeout, CancellationToken cancellationToken = default)
        => RunReadOnlyAsync(timeout, (connection, transaction) => ReadRowsAsync(connection, transaction, statement, cancellationToken),
            cancellationToken);

    private async Task<T> RunReadOnlyAsync<T>(TimeSpan timeout, Func<NpgsqlConnection, NpgsqlTransaction, Task<T>> action,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsNpgsql())
            throw new NotSupportedException("Truy vấn Data Model chỉ hỗ trợ PostgreSQL.");

        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
            await connection.OpenAsync(cancellationToken);

        try
        {
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            var timeoutMs = (int)Math.Clamp(timeout.TotalMilliseconds, 1000, 120_000);
            await ExecuteNonQueryAsync(connection, transaction, "SET TRANSACTION READ ONLY", cancellationToken);
            await ExecuteNonQueryAsync(connection, transaction, $"SET LOCAL statement_timeout = {timeoutMs}", cancellationToken);
            try
            {
                return await action(connection, transaction);
            }
            finally
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == QueryCanceledSqlState)
        {
            throw new ModelQueryTimeoutException("Truy vấn vượt quá thời gian cho phép.", ex);
        }
        finally
        {
            if (openedHere)
                await connection.CloseAsync();
        }
    }

    private static async Task ExecuteNonQueryAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<List<object?[]>> ReadRowsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        CompiledStatement statement, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(statement.Sql, connection, transaction);
        foreach (var (name, value) in statement.Parameters)
            command.Parameters.Add(new NpgsqlParameter(name.TrimStart('@'), value));

        var rows = new List<object?[]>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = new object?[reader.FieldCount];
            for (var i = 0; i < reader.FieldCount; i++)
                row[i] = ReadValue(reader, i);
            rows.Add(row);
        }
        return rows;
    }

    private static object? ReadValue(NpgsqlDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
            return null;

        return reader.GetDataTypeName(ordinal) switch
        {
            "date" => reader.GetFieldValue<DateOnly>(ordinal),
            "timestamp with time zone" => reader.GetFieldValue<DateTimeOffset>(ordinal),
            "timestamp without time zone" => DateTime.SpecifyKind(reader.GetDateTime(ordinal), DateTimeKind.Unspecified),
            "jsonb" or "json" => reader.GetString(ordinal),
            _ => reader.GetValue(ordinal),
        };
    }
}
