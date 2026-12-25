using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DataStudio.Query;

public sealed record ModelQueryRequest
{
    public Guid ModelId { get; init; }

    public bool UseDraft { get; init; }

    public QuerySpec Spec { get; init; } = new();

    public string? SubTenantId { get; init; }

    public IReadOnlyList<string>? DepartmentCodes { get; init; }

    public bool IsAdmin { get; init; }

    public bool HidePii { get; init; }

    public bool ForExport { get; init; }

    public const int ExportMaxRows = 100_000;
}

public sealed record ViewerDataScope
{
    public string? SubTenantId { get; init; }

    public IReadOnlyList<string>? DepartmentCodes { get; init; }

    public bool HidePii { get; init; }

    public bool IsAdmin { get; init; }

    public static readonly ViewerDataScope Unrestricted = new() { IsAdmin = true };
}

public interface IModelQueryService
{
    Task<BaseResult<TabularResult>> ExecuteAsync(ModelQueryRequest request, CancellationToken cancellationToken = default);

    Task<BaseResult<List<TabularColumn>>> ValidateAsync(ModelQueryRequest request, CancellationToken cancellationToken = default);

    Task InvalidateAsync(Guid modelId);
}

public sealed class ModelQueryService(
    IApplicationUnitOfWork uow,
    IModelQueryExecutor executor,
    ICacheService cache,
    ITenantContext tenantContext,
    ILogger<ModelQueryService> logger) : IModelQueryService
{
    public const string DefaultTimeZone = "Asia/Ho_Chi_Minh";

    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ViewerTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan AdminTimeout = TimeSpan.FromSeconds(30);
    private static readonly ConcurrentDictionary<string, Lazy<Task<TabularResult>>> InFlight = new();

    internal static readonly JsonSerializerOptions CacheJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new CacheCellConverter() },
    };

    public async Task<BaseResult<TabularResult>> ExecuteAsync(ModelQueryRequest request, CancellationToken cancellationToken = default)
    {
        var prepared = await PrepareAsync(request, cancellationToken);
        if (!prepared.Success)
            return BaseResult<TabularResult>.Failure(prepared.Errors!);
        var (tenantId, modelId, version, compiled) = prepared.Data!;
        var result = await RunCachedAsync(request, tenantId, modelId, version, compiled, cancellationToken);
        return result.Success ? BaseResult<TabularResult>.Ok(Mask(result.Data!, compiled.MaskedKeys)) : result;
    }

    public static TabularResult Mask(TabularResult result, IReadOnlyCollection<string> maskedKeys)
    {
        if (maskedKeys.Count == 0)
            return result;
        var indexes = result.Columns.Select((c, i) => (c, i)).Where(x => maskedKeys.Contains(x.c.Key)).Select(x => x.i).ToArray();
        List<object?[]> MaskRows(List<object?[]> rows) => rows.Select(r =>
        {
            var copy = (object?[])r.Clone();
            foreach (var i in indexes)
                if (i < copy.Length && copy[i] is not null)
                    copy[i] = MaskedValue;
            return copy;
        }).ToList();
        return result with
        {
            Rows = MaskRows(result.Rows),
            Comparison = result.Comparison is { } c ? c with { Rows = MaskRows(c.Rows) } : null,
        };
    }

    public const string MaskedValue = "••••";

    private static readonly QueryLimits ExportLimits = new()
    {
        DefaultAggregateRows = ModelQueryRequest.ExportMaxRows,
        MaxAggregateRows = ModelQueryRequest.ExportMaxRows,
        DefaultDetailRows = ModelQueryRequest.ExportMaxRows,
        MaxDetailRows = ModelQueryRequest.ExportMaxRows,
    };

    private async Task<BaseResult<TabularResult>> RunCachedAsync(ModelQueryRequest request, string tenantId, Guid modelId, int? version,
        CompiledQuery compiled, CancellationToken cancellationToken)
    {
        var timeout = request.IsAdmin || request.ForExport ? AdminTimeout : ViewerTimeout;
        try
        {
            if (request.UseDraft || request.ForExport)
                return BaseResult<TabularResult>.Ok(await RunAsync(compiled, version, timeout, cancellationToken));

            var key = CacheKey(tenantId, modelId, version!.Value, compiled);
            var cached = await cache.GetAsync<string>(key);
            if (cached is not null)
            {
                var hit = JsonSerializer.Deserialize<TabularResult>(cached, CacheJson)!;
                return BaseResult<TabularResult>.Ok(hit with { Meta = hit.Meta with { Cached = true } });
            }

            var lazy = InFlight.GetOrAdd(key, k => new Lazy<Task<TabularResult>>(async () =>
            {
                try
                {
                    var result = await RunAsync(compiled, version, timeout, CancellationToken.None);
                    await cache.SetAsync(key, JsonSerializer.Serialize(result, CacheJson), CacheTtl);
                    return result;
                }
                finally
                {
                    InFlight.TryRemove(key, out _);
                }
            }));
            return BaseResult<TabularResult>.Ok(await lazy.Value.WaitAsync(cancellationToken));
        }
        catch (ModelQueryTimeoutException)
        {
            return BaseResult<TabularResult>.Failure(new Error(ErrorCode.QueryTimeout,
                $"Truy vấn vượt quá {timeout.TotalSeconds:0} giây — hãy thu hẹp bộ lọc hoặc chuyển model sang chế độ materialized."));
        }
    }

    public async Task<BaseResult<List<TabularColumn>>> ValidateAsync(ModelQueryRequest request, CancellationToken cancellationToken = default)
    {
        var prepared = await PrepareAsync(request, cancellationToken);
        return prepared.Success
            ? BaseResult<List<TabularColumn>>.Ok(prepared.Data!.Compiled.Columns.ToList())
            : BaseResult<List<TabularColumn>>.Failure(prepared.Errors!);
    }

    private sealed record PreparedQuery(string TenantId, Guid ModelId, int? Version, CompiledQuery Compiled);

    private async Task<BaseResult<PreparedQuery>> PrepareAsync(ModelQueryRequest request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.TenantId;
        if (string.IsNullOrWhiteSpace(tenantId))
            return BaseResult<PreparedQuery>.Failure(new Error(ErrorCode.TenantNotFound, "Không xác định được tenant."));

        var model = await uow.Repository<DataModel>()
            .GetQueryable(x => x.Id == request.ModelId && !x.IsDeleted)
            .FirstOrDefaultAsync(cancellationToken);
        if (model is null)
            return BaseResult<PreparedQuery>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));

        string definitionJson;
        int? version = null;
        if (request.UseDraft)
        {
            definitionJson = model.DraftDefinitionJson;
        }
        else
        {
            if (model.PublishedVersion is null)
                return BaseResult<PreparedQuery>.Failure(new Error(ErrorCode.ModelNotPublished, "Mô hình dữ liệu chưa được xuất bản."));
            version = model.PublishedVersion;
            var published = await uow.Repository<DataModelVersion>()
                .GetQueryable(x => x.ModelId == model.Id && x.Version == version)
                .Select(x => x.DefinitionJson)
                .FirstOrDefaultAsync(cancellationToken);
            if (published is null)
                return BaseResult<PreparedQuery>.Failure(new Error(ErrorCode.ModelNotPublished, "Không tìm thấy bản xuất bản của mô hình."));
            definitionJson = published;
        }

        try
        {
            var input = await ModelInputLoader.LoadAsync(uow, model.Id, DataModelDefinition.Parse(definitionJson), version, cancellationToken,
                request.UseDraft ? AppCore.Domain.Constants.StorageModes.Virtual : model.StorageMode,
                request.UseDraft ? null : model.PhysicalTable);
            var ctx = CreateContext(tenantId, request.SubTenantId, request.DepartmentCodes) with { HidePii = request.HidePii };
            if (request.ForExport)
                ctx = ctx with { Limits = ExportLimits };
            return BaseResult<PreparedQuery>.Ok(new PreparedQuery(tenantId, model.Id, version, ModelQueryCompiler.Compile(input, request.Spec, ctx)));
        }
        catch (QueryCompileException ex)
        {
            return BaseResult<PreparedQuery>.Failure(new Error(ex.Code, ex.Message));
        }
        catch (JsonException ex)
        {
            return BaseResult<PreparedQuery>.Failure(new Error(ErrorCode.InvalidModelDefinition, $"Định nghĩa mô hình không đọc được: {ex.Message}"));
        }
    }

    public static QueryExecutionContext CreateContext(string tenantId, string? subTenantId = null,
        IReadOnlyList<string>? departmentCodes = null) => new()
    {
        TenantId = tenantId,
        TimeZone = DefaultTimeZone,
        Today = RelativeDateRanges.TodayIn(DefaultTimeZone),
        SubTenantId = subTenantId,
        DepartmentCodes = departmentCodes,
    };

    public Task InvalidateAsync(Guid modelId)
        => cache.RemoveByPrefixAsync($"dd:q:{tenantContext.TenantId}:{modelId}:");

    private async Task<TabularResult> RunAsync(CompiledQuery compiled, int? version, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var rows = await executor.ExecuteAsync(compiled, timeout, cancellationToken);
        stopwatch.Stop();
        if (stopwatch.ElapsedMilliseconds > 3000)
            logger.LogWarning("Truy vấn Data Model chậm: {ElapsedMs} ms, {RowCount} dòng", stopwatch.ElapsedMilliseconds, rows.Rows.Count);

        return new TabularResult
        {
            Columns = compiled.Columns,
            Rows = rows.Rows,
            Total = rows.Total,
            Comparison = compiled.ComparisonRange is { } range && rows.ComparisonRows is not null
                ? new TabularComparison { From = range.From, To = range.To, Rows = rows.ComparisonRows }
                : null,
            Meta = new TabularMeta
            {
                ModelVersion = version,
                Cached = false,
                GeneratedAt = DateTimeOffset.UtcNow,
                Truncated = rows.Rows.Count >= compiled.Limit && (rows.Total ?? 0) > rows.Rows.Count,
                DurationMs = stopwatch.ElapsedMilliseconds,
            },
        };
    }

    private static string CacheKey(string tenantId, Guid modelId, int version, CompiledQuery compiled)
    {
        var sb = new StringBuilder();
        foreach (var statement in new[] { compiled.Main, compiled.Count, compiled.Comparison })
        {
            if (statement is null)
                continue;
            sb.Append(statement.Sql).Append('\u001f');
            foreach (var (name, value) in statement.Parameters)
                sb.Append(name).Append('=').Append(JsonSerializer.Serialize(value)).Append('\u001f');
        }
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
        return $"dd:q:{tenantId}:{modelId}:v{version}:{hash}";
    }

    private sealed class CacheCellConverter : JsonConverter<object>
    {
        public override object? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.Null:
                    return null;
                case JsonTokenType.True:
                    return true;
                case JsonTokenType.False:
                    return false;
                case JsonTokenType.String:
                    return reader.GetString();
                case JsonTokenType.Number:
                    if (reader.TryGetInt64(out var integer))
                        return integer;
                    return reader.TryGetDecimal(out var dec) ? dec : reader.GetDouble();
                default:
                    using (var document = JsonDocument.ParseValue(ref reader))
                        return document.RootElement.Clone();
            }
        }

        public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
            => JsonSerializer.Serialize(writer, value, value.GetType(), options);
    }
}
