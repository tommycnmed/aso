using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DataStudio.Fields;

public sealed record DatasetFieldDto
{
    public Guid? Id { get; init; }
    public string Key { get; init; } = null!;
    public string JsonPath { get; init; } = null!;
    public string Label { get; init; } = null!;
    public string DataType { get; init; } = null!;
    public string? DisplayType { get; init; }
    public string? Locale { get; init; }
    public string? DateFormat { get; init; }
    public string? TimeZone { get; init; }
    public Dictionary<string, string>? EnumMap { get; init; }
    public Dictionary<string, string>? OptionColors { get; init; }
    public string OnError { get; init; } = CastErrorPolicies.Null;
    public string? DefaultValue { get; init; }
    public string? SemanticTag { get; init; }
    public bool IsPii { get; init; }
    public decimal? ValidRatio { get; init; }
    public int SortOrder { get; init; }
    public string Status { get; init; } = "active";
}

public sealed record FieldValidationDto
{
    public string Key { get; init; } = null!;
    public long Total { get; init; }
    public long NonEmpty { get; init; }
    public long Invalid { get; init; }
    public decimal ValidRatio { get; init; }
    public List<string> InvalidSamples { get; init; } = [];
}

public sealed record InferredFieldDto
{
    public InferredField Field { get; init; } = null!;
    public string? ExistingKey { get; init; }
}

public sealed record GetDatasetFieldsQuery(Guid DatasetId) : IRequest<BaseResult<List<DatasetFieldDto>>>;

public sealed record SaveDatasetFieldsCommand : IRequest<BaseResult<List<DatasetFieldDto>>>
{
    public Guid DatasetId { get; set; }
    public List<DatasetFieldDto> Fields { get; init; } = [];
}

public sealed record InferDatasetFieldsQuery(Guid DatasetId, int SampleSize = 1000) : IRequest<BaseResult<List<InferredFieldDto>>>;

public sealed record ValidateDatasetFieldsCommand : IRequest<BaseResult<List<FieldValidationDto>>>
{
    public Guid DatasetId { get; set; }
    public List<DatasetFieldDto>? Fields { get; init; }
}

public sealed class GetDatasetFieldsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetDatasetFieldsQuery, BaseResult<List<DatasetFieldDto>>>
{
    public async Task<BaseResult<List<DatasetFieldDto>>> Handle(GetDatasetFieldsQuery request, CancellationToken ct)
    {
        if (!await DatasetFieldRules.DatasetExistsAsync(uow, request.DatasetId, ct))
            return BaseResult<List<DatasetFieldDto>>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy dataset."));

        var fields = await uow.Repository<DatasetField>()
            .GetQueryable(x => x.DatasetId == request.DatasetId && !x.IsDeleted)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Key)
            .ToListAsync(ct);
        return BaseResult<List<DatasetFieldDto>>.Ok(fields.Select(DatasetFieldRules.ToDto).ToList());
    }
}

public sealed class SaveDatasetFieldsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<SaveDatasetFieldsCommand, BaseResult<List<DatasetFieldDto>>>
{
    public async Task<BaseResult<List<DatasetFieldDto>>> Handle(SaveDatasetFieldsCommand request, CancellationToken ct)
    {
        if (!await DatasetFieldRules.DatasetExistsAsync(uow, request.DatasetId, ct))
            return BaseResult<List<DatasetFieldDto>>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy dataset."));

        var errors = DatasetFieldRules.Validate(request.Fields);
        if (errors.Count > 0)
            return BaseResult<List<DatasetFieldDto>>.Failure(errors);

        var repo = uow.Repository<DatasetField>();
        var existing = await repo
            .GetQueryable(x => x.DatasetId == request.DatasetId && !x.IsDeleted, disableTracking: false)
            .ToListAsync(ct);
        var byKey = existing.ToDictionary(x => x.Key, StringComparer.Ordinal);

        foreach (var (dto, index) in request.Fields.Select((f, i) => (f, i)))
        {
            if (byKey.Remove(dto.Key, out var entity))
            {
                DatasetFieldRules.Apply(entity, dto, index);
                entity.Status = "active";
                await repo.UpdateAsync(entity, ct);
            }
            else
            {
                entity = new DatasetField { Id = Guid.NewGuid(), DatasetId = request.DatasetId, Key = dto.Key };
                DatasetFieldRules.Apply(entity, dto, index);
                await repo.AddAsync(entity, ct);
            }
        }

        foreach (var removed in byKey.Values.Where(x => x.Status != "deprecated"))
        {
            removed.Status = "deprecated";
            await repo.UpdateAsync(removed, ct);
        }

        await uow.SaveChangesAsync();

        var saved = await repo
            .GetQueryable(x => x.DatasetId == request.DatasetId && !x.IsDeleted)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Key)
            .ToListAsync(ct);
        return BaseResult<List<DatasetFieldDto>>.Ok(saved.Select(DatasetFieldRules.ToDto).ToList());
    }
}

public sealed class InferDatasetFieldsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<InferDatasetFieldsQuery, BaseResult<List<InferredFieldDto>>>
{
    public async Task<BaseResult<List<InferredFieldDto>>> Handle(InferDatasetFieldsQuery request, CancellationToken ct)
    {
        if (!await DatasetFieldRules.DatasetExistsAsync(uow, request.DatasetId, ct))
            return BaseResult<List<InferredFieldDto>>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy dataset."));

        var sampleSize = Math.Clamp(request.SampleSize, 10, 5000);
        var payloads = await uow.Repository<RawIngestRecord>()
            .GetQueryable(x => x.DatasetId == request.DatasetId && !x.IsDeleted)
            .OrderByDescending(x => x.ReceivedAt)
            .Take(sampleSize)
            .Select(x => x.Payload)
            .ToListAsync(ct);

        var existing = await uow.Repository<DatasetField>()
            .GetQueryable(x => x.DatasetId == request.DatasetId && !x.IsDeleted)
            .Select(x => new { x.Key, x.JsonPath })
            .ToListAsync(ct);
        var byPath = existing.GroupBy(x => x.JsonPath).ToDictionary(g => g.Key, g => g.First().Key);

        var inferred = FieldTypeInference.Infer(payloads);
        return BaseResult<List<InferredFieldDto>>.Ok(inferred
            .Select(f => new InferredFieldDto { Field = f, ExistingKey = byPath.GetValueOrDefault(f.JsonPath) })
            .ToList());
    }
}

public sealed class ValidateDatasetFieldsHandler(
    IApplicationUnitOfWork uow,
    IModelQueryExecutor executor,
    ITenantContext tenantContext)
    : IRequestHandler<ValidateDatasetFieldsCommand, BaseResult<List<FieldValidationDto>>>
{
    private const int MaxRows = 20_000;
    private const int MaxFields = 100;

    public async Task<BaseResult<List<FieldValidationDto>>> Handle(ValidateDatasetFieldsCommand request, CancellationToken ct)
    {
        if (!await DatasetFieldRules.DatasetExistsAsync(uow, request.DatasetId, ct))
            return BaseResult<List<FieldValidationDto>>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy dataset."));

        var repo = uow.Repository<DatasetField>();
        List<DatasetField>? saved = null;
        List<DatasetFieldDto> fields;
        if (request.Fields is { } draft)
        {
            var errors = DatasetFieldRules.Validate(draft);
            if (errors.Count > 0)
                return BaseResult<List<FieldValidationDto>>.Failure(errors);
            fields = draft;
        }
        else
        {
            saved = await repo.GetQueryable(x => x.DatasetId == request.DatasetId && !x.IsDeleted, disableTracking: false)
                .OrderBy(x => x.SortOrder).ToListAsync(ct);
            fields = saved.Select(DatasetFieldRules.ToDto).ToList();
        }
        if (fields.Count == 0)
            return BaseResult<List<FieldValidationDto>>.Ok([]);
        if (fields.Count > MaxFields)
            return BaseResult<List<FieldValidationDto>>.Failure(new Error(ErrorCode.BadRequest, $"Kiểm tra tối đa {MaxFields} trường mỗi lần."));

        var bag = new SqlParameterBag();
        var select = new List<string> { "COUNT(*)" };
        foreach (var field in fields)
        {
            var info = DatasetFieldRules.ToInfo(field);
            var raw = JsonPathSql.Accessor("r.payload", info.JsonPath);
            var typed = DatasetFieldSql.Typed(raw, info, ModelQueryService.DefaultTimeZone);
            var invalid = $"{DatasetFieldSql.HasValue(raw)} AND {typed} IS NULL";
            select.Add($"COUNT(*) FILTER (WHERE {DatasetFieldSql.HasValue(raw)})");
            select.Add($"COUNT(*) FILTER (WHERE {invalid})");
            select.Add($"(SELECT array_agg(v) FROM (SELECT DISTINCT left(dh_try_text({raw}), 200) AS v FROM r WHERE {invalid} LIMIT 20) AS s)");
        }
        var sql = $"WITH r AS (SELECT payload FROM raw_ingest_records WHERE tenant_id = {bag.Add(tenantContext.TenantId!)} " +
                  $"AND dataset_id = {bag.Add(request.DatasetId)} AND is_deleted = false ORDER BY received_at DESC LIMIT {MaxRows}) " +
                  $"SELECT {string.Join(", ", select)} FROM r";

        List<object?[]> rows;
        try
        {
            rows = await executor.ExecuteStatementAsync(new CompiledStatement(sql, bag.Items.ToList()), TimeSpan.FromSeconds(30), ct);
        }
        catch (QueryCompileException ex)
        {
            return BaseResult<List<FieldValidationDto>>.Failure(new Error(ex.Code, ex.Message));
        }
        catch (ModelQueryTimeoutException)
        {
            return BaseResult<List<FieldValidationDto>>.Failure(new Error(ErrorCode.QueryTimeout, "Kiểm tra dữ liệu quá thời gian cho phép."));
        }

        var row = rows[0];
        var total = Convert.ToInt64(row[0]);
        var result = new List<FieldValidationDto>();
        for (var i = 0; i < fields.Count; i++)
        {
            var nonEmpty = Convert.ToInt64(row[1 + i * 3]);
            var invalid = Convert.ToInt64(row[2 + i * 3]);
            result.Add(new FieldValidationDto
            {
                Key = fields[i].Key,
                Total = total,
                NonEmpty = nonEmpty,
                Invalid = invalid,
                ValidRatio = nonEmpty == 0 ? 100m : Math.Round((nonEmpty - invalid) * 100m / nonEmpty, 2),
                InvalidSamples = (row[3 + i * 3] as string[])?.ToList() ?? [],
            });
        }

        if (saved is not null)
        {
            foreach (var (entity, validation) in saved.Zip(result))
            {
                entity.ValidRatio = validation.ValidRatio;
                await repo.UpdateAsync(entity, ct);
            }
            await uow.SaveChangesAsync();
        }

        return BaseResult<List<FieldValidationDto>>.Ok(result);
    }
}

public static partial class DatasetFieldRules
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Task<bool> DatasetExistsAsync(IApplicationUnitOfWork uow, Guid datasetId, CancellationToken ct)
        => uow.Repository<DataDataset>().GetQueryable(x => x.Id == datasetId && !x.IsDeleted).AnyAsync(ct);

    public static List<Error> Validate(IReadOnlyList<DatasetFieldDto> fields)
    {
        var errors = new List<Error>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (f, i) in fields.Select((f, i) => (f, i)))
        {
            var at = $"fields[{i}]";
            void Fail(string message) => errors.Add(new Error(ErrorCode.FieldDataInvalid, $"{at} ({f.Key}): {message}", at));

            if (string.IsNullOrWhiteSpace(f.Key) || !KeyPattern().IsMatch(f.Key))
                Fail("key chỉ gồm chữ thường, số, gạch dưới và bắt đầu bằng chữ.");
            else if (!keys.Add(f.Key))
                Fail("key bị trùng.");
            if (string.IsNullOrWhiteSpace(f.Label) || f.Label.Length > 200)
                Fail("nhãn bắt buộc, tối đa 200 ký tự.");
            if (!DataTypes.All.Contains(f.DataType ?? ""))
                Fail($"kiểu dữ liệu '{f.DataType}' không hợp lệ.");
            if (f.DisplayType is not null && !DisplayTypes.All.Contains(f.DisplayType))
                Fail($"kiểu hiển thị '{f.DisplayType}' không hợp lệ.");
            if (f.OnError is not (CastErrorPolicies.Null or CastErrorPolicies.Default or CastErrorPolicies.RejectRow))
                Fail($"xử lý lỗi '{f.OnError}' không hợp lệ (null, default, reject_row).");
            if (f.Locale is not (null or "vi" or "en" or "auto"))
                Fail("locale phải là vi, en hoặc auto.");
            if (!DatasetFieldSql.IsValidDateFormat(f.DateFormat))
                Fail($"định dạng ngày '{f.DateFormat}' không hợp lệ.");
            if (f.TimeZone is not null && !SqlText.IsValidTimeZone(f.TimeZone))
                Fail($"múi giờ '{f.TimeZone}' không hợp lệ.");
            if (f.SemanticTag is not null && !TagPattern().IsMatch(f.SemanticTag))
                Fail("thẻ ngữ nghĩa chỉ gồm chữ thường, số, gạch dưới.");

            try
            {
                JsonPathSql.Parse(f.JsonPath);
            }
            catch (QueryCompileException ex)
            {
                Fail(ex.Message);
            }

            if (f.OnError == CastErrorPolicies.Default)
            {
                if (string.IsNullOrEmpty(f.DefaultValue))
                    Fail("cần giá trị mặc định khi xử lý lỗi là 'default'.");
                else if (DataTypes.All.Contains(f.DataType ?? ""))
                {
                    try
                    {
                        DatasetFieldSql.ParseDefault(ToInfo(f));
                    }
                    catch (QueryCompileException ex)
                    {
                        Fail(ex.Message);
                    }
                }
            }
        }
        return errors;
    }

    public static void Apply(DatasetField entity, DatasetFieldDto dto, int index)
    {
        entity.Key = dto.Key;
        entity.JsonPath = dto.JsonPath;
        entity.Label = dto.Label.Trim();
        entity.DataType = dto.DataType;
        entity.DisplayType = dto.DisplayType;
        entity.ParseOptionsJson = dto.Locale is null && dto.DateFormat is null && dto.TimeZone is null
            ? null
            : JsonSerializer.Serialize(new { locale = dto.Locale, dateFormat = dto.DateFormat, timeZone = dto.TimeZone }, Json);
        entity.EnumMapJson = dto.EnumMap is { Count: > 0 } ? JsonSerializer.Serialize(dto.EnumMap, Json) : null;
        entity.OptionColorsJson = dto.OptionColors is { Count: > 0 } ? JsonSerializer.Serialize(dto.OptionColors, Json) : null;
        entity.OnError = dto.OnError;
        entity.DefaultValue = dto.DefaultValue;
        entity.SemanticTag = dto.SemanticTag;
        entity.IsPii = dto.IsPii;
        entity.SortOrder = index;
    }

    public static DatasetFieldDto ToDto(DatasetField entity)
    {
        string? locale = null, dateFormat = null, timeZone = null;
        if (!string.IsNullOrWhiteSpace(entity.ParseOptionsJson))
        {
            var options = JsonSerializer.Deserialize<Dictionary<string, string?>>(entity.ParseOptionsJson, Json);
            locale = options?.GetValueOrDefault("locale");
            dateFormat = options?.GetValueOrDefault("dateFormat");
            timeZone = options?.GetValueOrDefault("timeZone");
        }
        return new DatasetFieldDto
        {
            Id = entity.Id,
            Key = entity.Key,
            JsonPath = entity.JsonPath,
            Label = entity.Label,
            DataType = entity.DataType,
            DisplayType = entity.DisplayType,
            Locale = locale,
            DateFormat = dateFormat,
            TimeZone = timeZone,
            EnumMap = entity.EnumMapJson is null ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(entity.EnumMapJson, Json),
            OptionColors = entity.OptionColorsJson is null ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(entity.OptionColorsJson, Json),
            OnError = entity.OnError,
            DefaultValue = entity.DefaultValue,
            SemanticTag = entity.SemanticTag,
            IsPii = entity.IsPii,
            ValidRatio = entity.ValidRatio,
            SortOrder = entity.SortOrder,
            Status = entity.Status,
        };
    }

    public static DatasetFieldInfo ToInfo(DatasetFieldDto dto) => new()
    {
        Key = dto.Key,
        JsonPath = dto.JsonPath,
        Label = dto.Label,
        DataType = dto.DataType,
        DisplayType = dto.DisplayType,
        Locale = dto.Locale,
        DateFormat = dto.DateFormat,
        TimeZone = dto.TimeZone,
        OnError = dto.OnError,
        DefaultValue = dto.DefaultValue,
        SemanticTag = dto.SemanticTag,
        IsPii = dto.IsPii,
    };

    public static DatasetFieldInfo ToInfo(DatasetField entity) => ToInfo(ToDto(entity));

    [GeneratedRegex("^[a-z][a-z0-9_]{0,99}$")]
    private static partial Regex KeyPattern();

    [GeneratedRegex("^[a-z][a-z0-9_]{0,49}$")]
    private static partial Regex TagPattern();
}
