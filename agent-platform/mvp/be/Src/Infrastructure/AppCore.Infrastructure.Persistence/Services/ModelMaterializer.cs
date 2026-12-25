using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DataStudio;
using AppCore.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Services;

public sealed class ModelMaterializer(
    ApplicationDbContext dbContext,
    IApplicationUnitOfWork uow,
    ICacheService cache,
    ITenantContext tenantContext,
    ILogger<ModelMaterializer> logger) : IModelMaterializer
{
    private const string MartSchema = "mart";
    private const string StatusRunning = "running";
    private const string StatusSucceeded = "succeeded";
    private const string StatusFailed = "failed";
    private const int MaxErrorMessage = 2000;

    public async Task<BaseResult<ModelRefreshOutcome>> RefreshAsync(Guid modelId, string trigger, CancellationToken ct = default)
    {
        var tenantId = tenantContext.TenantId;
        if (string.IsNullOrWhiteSpace(tenantId))
            return BaseResult<ModelRefreshOutcome>.Failure(new Error(ErrorCode.TenantNotFound, "Không xác định được tenant."));

        var repo = uow.Repository<DataModel>();
        var model = await repo.GetQueryable(x => x.Id == modelId && !x.IsDeleted, disableTracking: false)
            .FirstOrDefaultAsync(ct);
        if (model is null)
            return BaseResult<ModelRefreshOutcome>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));
        if (model.Status != ModelStatuses.Published || model.PublishedVersion is null)
            return BaseResult<ModelRefreshOutcome>.Failure(new Error(ErrorCode.ModelNotPublished, "Mô hình dữ liệu chưa được xuất bản."));
        if (model.StorageMode != StorageModes.Materialized)
            return BaseResult<ModelRefreshOutcome>.Failure(new Error(ErrorCode.BadRequest,
                "Model đang ở chế độ virtual — đổi sang materialized trước khi làm mới."));

        var version = model.PublishedVersion.Value;
        var definitionJson = await uow.Repository<DataModelVersion>()
            .GetQueryable(x => x.ModelId == model.Id && x.Version == version)
            .Select(x => x.DefinitionJson)
            .FirstOrDefaultAsync(ct);
        if (definitionJson is null)
            return BaseResult<ModelRefreshOutcome>.Failure(new Error(ErrorCode.ModelNotPublished,
                "Không tìm thấy bản xuất bản của mô hình."));

        var run = new ModelRefreshRun
        {
            Id = Guid.NewGuid(),
            ModelId = model.Id,
            Version = version,
            Trigger = string.IsNullOrWhiteSpace(trigger) ? "manual" : trigger,
            Status = StatusRunning,
            StartedAt = DateTimeOffset.UtcNow,
        };
        await uow.Repository<ModelRefreshRun>().AddAsync(run, ct);
        await uow.SaveChangesAsync();

        var table = PhysicalTableName(model.Id, version);
        long rows;
        try
        {
            var definition = DataModelDefinition.Parse(definitionJson);
            var input = await ModelInputLoader.LoadAsync(uow, model.Id, definition, version, ct);
            rows = await WritePhysicalAsync(model.Id, tenantId, table, input, ct);
        }
        catch (QueryCompileException ex)
        {
            return await FailAsync(run, ex.Message, ErrorCode.InvalidModelDefinition, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Làm mới model materialized {ModelId} thất bại.", model.Id);
            return await FailAsync(run, ex.Message, ErrorCode.Exception, ct);
        }

        model.PhysicalTable = $"{MartSchema}.{table}";
        model.LastRefreshedAt = DateTimeOffset.UtcNow;
        model.RowCount = rows;
        await repo.UpdateAsync(model, ct);

        run.Status = StatusSucceeded;
        run.FinishedAt = DateTimeOffset.UtcNow;
        run.RowsWritten = rows;
        await uow.Repository<ModelRefreshRun>().UpdateAsync(run, ct);
        await uow.SaveChangesAsync();

        await cache.RemoveByPrefixAsync($"dd:q:{tenantId}:{model.Id}:");

        return BaseResult<ModelRefreshOutcome>.Ok(
            new ModelRefreshOutcome(run.Id, model.Id, version, rows, model.PhysicalTable));
    }

    public async Task<int> RefreshDependentsAsync(IReadOnlyCollection<Guid> datasetIds, string trigger, CancellationToken ct = default)
    {
        if (datasetIds.Count == 0)
            return 0;

        var ids = datasetIds.Distinct().ToList();
        var modelIds = await uow.Repository<DataDependency>()
            .GetQueryable(x => x.SourceType == DependencyTypes.Model && x.TargetType == DependencyTypes.Dataset
                && ids.Contains(x.TargetId) && !x.IsDeleted)
            .Select(x => x.SourceId)
            .Distinct()
            .ToListAsync(ct);
        if (modelIds.Count == 0)
            return 0;

        var models = await uow.Repository<DataModel>()
            .GetQueryable(x => modelIds.Contains(x.Id) && !x.IsDeleted && x.StorageMode == StorageModes.Materialized)
            .Select(x => new { x.Id, x.RefreshPolicyJson })
            .ToListAsync(ct);

        var refreshed = 0;
        foreach (var model in models)
        {
            var policy = ModelRefreshSchedule.Parse(model.RefreshPolicyJson);
            if (trigger == "sync" && !policy.OnSync)
                continue;
            if (trigger == "form" && !policy.OnForm)
                continue;

            var result = await RefreshAsync(model.Id, trigger, ct);
            if (result.Success)
                refreshed++;
        }

        return refreshed;
    }

    private async Task<long> WritePhysicalAsync(Guid modelId, string tenantId, string table,
        ModelCompileInput input, CancellationToken ct)
    {
        var context = new QueryExecutionContext
        {
            TenantId = tenantId,
            TimeZone = ModelQueryService.DefaultTimeZone,
            Today = RelativeDateRanges.TodayIn(ModelQueryService.DefaultTimeZone),
        };
        var bag = new SqlParameterBag();
        var extraFields = ModelBaseBuilder.RlsExtraFields(input.Definition);
        var baseModel = ModelBaseBuilder.Build(input, context, bag, extraFields: extraFields);

        var staging = table + "__new";
        var columns = new List<string> { $"{SqlText.Identifier("tenant_id")} text NOT NULL" };
        columns.AddRange(baseModel.Ordered.Select(c => $"{SqlText.Identifier(c.Alias)} {PgType(c.DataType)}"));
        columns.AddRange(Enumerable.Range(0, extraFields.Count).Select(i => $"{SqlText.Identifier($"__rls{i}")} text"));

        var columnNames = new List<string> { SqlText.Identifier("tenant_id") };
        columnNames.AddRange(baseModel.Ordered.Select(c => SqlText.Identifier(c.Alias)));
        columnNames.AddRange(Enumerable.Range(0, extraFields.Count).Select(i => SqlText.Identifier($"__rls{i}")));

        var tenantParam = bag.Add(tenantId);
        var selectList = new List<string> { tenantParam };
        selectList.AddRange(baseModel.Ordered.Select(c => SqlText.Identifier(c.Alias)));
        selectList.AddRange(Enumerable.Range(0, extraFields.Count).Select(i => SqlText.Identifier($"__rls{i}")));

        var insertSql = $"INSERT INTO {Qualified(MartSchema, staging)} ({string.Join(", ", columnNames)}) " +
                        $"SELECT {string.Join(", ", selectList)} FROM ({baseModel.Sql}) AS src";

        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
            await connection.OpenAsync(ct);

        try
        {
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            try
            {
                await ExecuteAsync(connection, transaction, "SET LOCAL statement_timeout = '15min'", ct);

                var lockKey = SqlText.Quote("dd:model-refresh:" + modelId);
                if (!await ScalarBoolAsync(connection, transaction,
                        $"SELECT pg_try_advisory_xact_lock(hashtext({lockKey}))", ct))
                    throw new InvalidOperationException("Model đang được làm mới bởi tiến trình khác.");

                await ExecuteAsync(connection, transaction,
                    $"CREATE SCHEMA IF NOT EXISTS {SqlText.Identifier(MartSchema)}", ct);
                await ExecuteAsync(connection, transaction,
                    $"DROP TABLE IF EXISTS {Qualified(MartSchema, staging)}", ct);
                await ExecuteAsync(connection, transaction,
                    $"CREATE TABLE {Qualified(MartSchema, staging)} ({string.Join(", ", columns)})", ct);
                var inserted = await ExecuteAsync(connection, transaction, insertSql, bag.Items, ct);

                await ExecuteAsync(connection, transaction,
                    $"DROP TABLE IF EXISTS {Qualified(MartSchema, table)}", ct);
                await ExecuteAsync(connection, transaction,
                    $"ALTER TABLE {Qualified(MartSchema, staging)} RENAME TO {SqlText.Identifier(table)}", ct);

                var indexColumns = new List<string> { SqlText.Identifier("tenant_id") };
                indexColumns.AddRange(baseModel.Ordered
                    .Where(c => c.Role is FieldRoles.Time or FieldRoles.Dimension)
                    .Take(8)
                    .Select(c => SqlText.Identifier(c.Alias)));
                await ExecuteAsync(connection, transaction,
                    $"CREATE INDEX IF NOT EXISTS {SqlText.Identifier($"ix_{table}_lookup")} ON {Qualified(MartSchema, table)} " +
                    $"({string.Join(", ", indexColumns)})", ct);

                await transaction.CommitAsync(ct);
                return inserted;
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }
        finally
        {
            if (openedHere)
                await connection.CloseAsync();
        }
    }

    private static string PhysicalTableName(Guid modelId, int version)
        => $"m_{modelId.ToString("N")[..12]}_v{version}";

    private static string Qualified(string schema, string table)
        => $"{SqlText.Identifier(schema)}.{SqlText.Identifier(table)}";

    private static string PgType(string dataType) => dataType switch
    {
        DataTypes.Integer or DataTypes.Decimal or DataTypes.Money or DataTypes.Percent => "numeric",
        DataTypes.Boolean => "boolean",
        DataTypes.Date => "date",
        DataTypes.DateTime => "timestamp with time zone",
        DataTypes.Json or DataTypes.Array => "jsonb",
        _ => "text",
    };

    private async Task<BaseResult<ModelRefreshOutcome>> FailAsync(ModelRefreshRun run, string message, ErrorCode code, CancellationToken ct)
    {
        run.Status = StatusFailed;
        run.FinishedAt = DateTimeOffset.UtcNow;
        run.ErrorMessage = message.Length > MaxErrorMessage ? message[..MaxErrorMessage] : message;
        await uow.Repository<ModelRefreshRun>().UpdateAsync(run, ct);
        await uow.SaveChangesAsync();
        return BaseResult<ModelRefreshOutcome>.Failure(new Error(code, message));
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql,
        CancellationToken ct)
        => await ExecuteAsync(connection, transaction, sql, [], ct);

    private static async Task<int> ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql,
        IReadOnlyList<KeyValuePair<string, object>> parameters, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
            command.Parameters.Add(new NpgsqlParameter(name.TrimStart('@'), value));
        return await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<bool> ScalarBoolAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        var result = await command.ExecuteScalarAsync(ct);
        return result is true;
    }
}
