using AppCore.Application.Features.Connections;
using AppCore.Application.Helpers;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using AppCore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DataHub;

public record DatasetDto
{
    public Guid Id { get; set; }
    public Guid ConnectionId { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Kind { get; set; } = null!;
    public string? ExternalRef { get; set; }
    public string[]? Columns { get; set; }
    public int RowCount { get; set; }
    public DateTimeOffset? LastSyncedAt { get; set; }
    public string LastSyncStatus { get; set; } = null!;
    public bool IsEnabled { get; set; }
    public List<string> DepartmentCodes { get; set; } = [];
}

public sealed record FacetCountDto(string Value, int Count);

public sealed record ConnectionDatasetCountDto(Guid ConnectionId, int Count);

public sealed record DatasetFacetsDto
{
    public List<ConnectionDatasetCountDto> Connections { get; init; } = [];
    public List<FacetCountDto> Sources { get; init; } = [];
    public List<FacetCountDto> DataTypes { get; init; } = [];
    public List<FacetCountDto> Statuses { get; init; } = [];
}

public record RawRecordDto
{
    public Guid Id { get; set; }
    public string ExternalId { get; set; } = null!;

    public Guid? BatchId { get; set; }

    public int? BatchVersion { get; set; }
    public Dictionary<string, object?> Payload { get; set; } = null!;
    public DateTimeOffset ReceivedAt { get; set; }
    public bool Processed { get; set; }
}

public sealed record IngestRawRecordItem
{
    public string? ExternalId { get; init; }
    public string Payload { get; init; } = null!;
}

public sealed record IngestRawRecordsRequest
{
    public Guid? BatchId { get; init; }

    public List<IngestRawRecordItem> Records { get; init; } = [];
}

public sealed record IngestRawRecordsResponse(
    Guid DatasetId,
    Guid BatchId,
    int Version,
    int Received,
    int Created,
    int Updated);

public record RawIngestBatchDto
{
    public Guid Id { get; set; }
    public Guid DatasetId { get; set; }
    public int Version { get; set; }
    public int RecordCount { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
}

public sealed record DeleteRawRecordsResponse(
    Guid DatasetId,
    Guid BatchId,
    int Version,
    int Deleted,
    int RemainingInBatch);

public record SyncJobDto
{
    public Guid Id { get; set; }
    public Guid ConnectionId { get; set; }
    public string? ConnectionName { get; set; }
    public Guid? DatasetId { get; set; }
    public string? DatasetName { get; set; }
    public string JobType { get; set; } = null!;
    public string TargetEntity { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string TriggeredBy { get; set; } = null!;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public long? DurationMs { get; set; }
    public int RecordsProcessed { get; set; }
    public int RecordsCreated { get; set; }
    public int RecordsUpdated { get; set; }
    public int RecordsDeleted { get; set; }
    public int ErrorsCount { get; set; }
    public string? ErrorMessage { get; set; }
}

public record GetDatasetsQuery : IRequest<PagedResponse<DatasetDto>>
{
    public Guid? ConnectionId { get; set; }
    public string? DepartmentCode { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    public string? Search { get; set; }

    public string? Source { get; set; }

    public string? DataType { get; set; }

    public string? Status { get; set; }

    public DateTimeOffset? SyncedFrom { get; set; }

    public DateTimeOffset? SyncedTo { get; set; }

    public string? SortBy { get; set; }
    public bool SortDesc { get; set; }
}

public record GetDatasetFacetsQuery : IRequest<BaseResult<DatasetFacetsDto>>
{
    public Guid? ConnectionId { get; set; }
}

public record GetDatasetRecordsQuery : IRequest<PagedResponse<RawRecordDto>>
{
    public Guid DatasetId { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;

    public string? Search { get; set; }

    public Guid? BatchId { get; set; }
}

public sealed record IngestExternalRawDataCommand : IRequest<BaseResult<IngestRawRecordsResponse>>
{
    public string Source { get; init; } = null!;
    public string DataType { get; init; } = null!;
    public string TenantCode { get; init; } = null!;
    public IngestRawRecordsRequest Request { get; init; } = null!;
}

public sealed record GetExternalRawBatchesQuery : IRequest<PagedResponse<RawIngestBatchDto>>
{
    public string Source { get; init; } = null!;
    public string DataType { get; init; } = null!;
    public string TenantCode { get; init; } = null!;
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record DeleteExternalRawDataCommand : IRequest<BaseResult<DeleteRawRecordsResponse>>
{
    public string Source { get; init; } = null!;
    public string DataType { get; init; } = null!;
    public string TenantCode { get; init; } = null!;

    public Guid BatchId { get; init; }

    public string? ExternalId { get; init; }
}

public record GetDatasetBatchesQuery : IRequest<PagedResponse<RawIngestBatchDto>>
{
    public Guid DatasetId { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public record DeleteDatasetBatchCommand : IRequest<BaseResult<DeleteRawRecordsResponse>>
{
    public Guid DatasetId { get; set; }
    public Guid BatchId { get; set; }

    public Guid? RecordId { get; set; }
}

public record TriggerDatasetSyncCommand : IRequest<BaseResult<SyncRunResultDto>>
{
    public Guid DatasetId { get; set; }
}

public record SetDatasetDepartmentsCommand : IRequest<BaseResult<DatasetDto>>
{
    public Guid DatasetId { get; set; }

    public List<string> DepartmentCodes { get; set; } = [];
}

public sealed record BulkSetDatasetDepartmentsResponse(int Datasets, int Added, int Removed);

public record BulkSetDatasetDepartmentsCommand : IRequest<BaseResult<BulkSetDatasetDepartmentsResponse>>
{
    public List<Guid> DatasetIds { get; set; } = [];

    public List<string> DepartmentCodes { get; set; } = [];

    public string Mode { get; set; } = "add";
}

public record GetSyncJobsQuery : IRequest<PagedResponse<SyncJobDto>>
{
    public Guid? ConnectionId { get; set; }
    public Guid? DatasetId { get; set; }
    public string? Status { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public record GetSyncJobByIdQuery : IRequest<BaseResult<SyncJobDto>>
{
    public Guid Id { get; set; }
}

public class GetDatasetsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetDatasetsQuery, PagedResponse<DatasetDto>>
{
    public async Task<PagedResponse<DatasetDto>> Handle(GetDatasetsQuery request, CancellationToken ct)
    {
        var datasetRepo = uow.Repository<DataDataset>();
        var assignmentRepo = uow.Repository<DatasetDepartmentAssignment>();

        var query = datasetRepo.GetQueryable(x => !x.IsDeleted);

        if (request.ConnectionId.HasValue)
            query = query.Where(x => x.ConnectionId == request.ConnectionId.Value);

        if (!string.IsNullOrWhiteSpace(request.DepartmentCode))
        {
            var normalized = DepartmentEnums.Normalize(request.DepartmentCode);
            if (normalized is null)
                return PagedResponse<DatasetDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Phòng ban không hợp lệ."));

            var datasetIds = await assignmentRepo
                .GetQueryable(x => x.DepartmentCode == normalized)
                .Select(x => x.DatasetId)
                .ToListAsync(ct);
            query = query.Where(x => datasetIds.Contains(x.Id));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(x => x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(request.Source))
        {
            var prefix = request.Source.Trim().ToLowerInvariant() + ":";
            query = query.Where(x => x.Code.StartsWith(prefix));
        }

        if (!string.IsNullOrWhiteSpace(request.DataType))
        {
            var suffix = ":" + request.DataType.Trim().ToLowerInvariant();
            query = query.Where(x => x.Code.EndsWith(suffix));
        }

        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(x => x.LastSyncStatus == request.Status);
        if (request.SyncedFrom.HasValue)
            query = query.Where(x => x.LastSyncedAt >= request.SyncedFrom.Value);
        if (request.SyncedTo.HasValue)
            query = query.Where(x => x.LastSyncedAt < request.SyncedTo.Value);

        var ordered = (request.SortBy?.ToLowerInvariant(), request.SortDesc) switch
        {
            ("rowcount", false) => query.OrderBy(x => x.RowCount).ThenBy(x => x.Name),
            ("rowcount", true) => query.OrderByDescending(x => x.RowCount).ThenBy(x => x.Name),
            ("lastsyncedat", false) => query.OrderBy(x => x.LastSyncedAt).ThenBy(x => x.Name),
            ("lastsyncedat", true) => query.OrderByDescending(x => x.LastSyncedAt).ThenBy(x => x.Name),
            (_, true) => query.OrderByDescending(x => x.Name),
            _ => query.OrderBy(x => x.Name),
        };

        var total = await query.CountAsync(ct);
        var items = await ordered
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var pageIds = items.Select(x => x.Id).ToList();
        var assignments = await assignmentRepo
            .GetQueryable(x => pageIds.Contains(x.DatasetId))
            .ToListAsync(ct);
        var departmentMap = assignments
            .GroupBy(x => x.DatasetId)
            .ToDictionary(g => g.Key, g => g.Select(a => a.DepartmentCode).OrderBy(c => c).ToList());

        return new PagedResponse<DatasetDto>
        {
            Success = true,
            Data = items.Select(d => new DatasetDto
            {
                Id = d.Id,
                ConnectionId = d.ConnectionId,
                Code = d.Code,
                Name = d.Name,
                Kind = d.Kind,
                ExternalRef = d.ExternalRef,
                Columns = d.Columns,
                RowCount = d.RowCount,
                LastSyncedAt = d.LastSyncedAt,
                LastSyncStatus = d.LastSyncStatus,
                IsEnabled = d.IsEnabled,
                DepartmentCodes = departmentMap.GetValueOrDefault(d.Id, []),
            }).ToList(),
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            TotalItems = total,
            TotalPages = (int)Math.Ceiling(total / (double)request.PageSize),
        };
    }
}

public class GetDatasetFacetsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetDatasetFacetsQuery, BaseResult<DatasetFacetsDto>>
{
    public async Task<BaseResult<DatasetFacetsDto>> Handle(GetDatasetFacetsQuery request, CancellationToken ct)
    {
        var datasetRepo = uow.Repository<DataDataset>();

        var connections = await datasetRepo
            .GetQueryable(x => !x.IsDeleted)
            .GroupBy(x => x.ConnectionId)
            .Select(g => new ConnectionDatasetCountDto(g.Key, g.Count()))
            .ToListAsync(ct);

        if (!request.ConnectionId.HasValue)
            return BaseResult<DatasetFacetsDto>.Ok(new DatasetFacetsDto { Connections = connections });

        var connectionId = request.ConnectionId.Value;
        var statuses = await datasetRepo
            .GetQueryable(x => !x.IsDeleted && x.ConnectionId == connectionId)
            .GroupBy(x => x.LastSyncStatus)
            .Select(g => new FacetCountDto(g.Key, g.Count()))
            .ToListAsync(ct);

        var pushCodes = await datasetRepo
            .GetQueryable(x => !x.IsDeleted && x.ConnectionId == connectionId && x.Kind == "external_json")
            .Select(x => x.Code)
            .ToListAsync(ct);
        var parts = pushCodes
            .Select(code => code.Split(':', 2))
            .Where(p => p.Length == 2)
            .ToList();

        static List<FacetCountDto> Count(IEnumerable<string> values) => values
            .GroupBy(v => v, StringComparer.Ordinal)
            .Select(g => new FacetCountDto(g.Key, g.Count()))
            .OrderBy(f => f.Value, StringComparer.Ordinal)
            .ToList();

        return BaseResult<DatasetFacetsDto>.Ok(new DatasetFacetsDto
        {
            Connections = connections,
            Sources = Count(parts.Select(p => p[0])),
            DataTypes = Count(parts.Select(p => p[1])),
            Statuses = statuses.OrderBy(s => s.Value, StringComparer.Ordinal).ToList(),
        });
    }
}

public class GetDatasetRecordsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetDatasetRecordsQuery, PagedResponse<RawRecordDto>>
{
    public async Task<PagedResponse<RawRecordDto>> Handle(GetDatasetRecordsQuery request, CancellationToken ct)
    {
        var dataset = await uow.Repository<DataDataset>().GetByIdAsync(request.DatasetId, ct);
        if (dataset is null || dataset.IsDeleted)
            return PagedResponse<RawRecordDto>.Failure(new Error(ErrorCode.NotFound, "Dataset not found"));

        var repo = uow.Repository<RawIngestRecord>();
        var query = repo.GetQueryable(x => x.DatasetId == request.DatasetId && !x.IsDeleted);

        if (request.BatchId.HasValue)
            query = query.Where(x => x.BatchId == request.BatchId.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(x => x.ExternalId.ToLower().Contains(term));
        }

        var result = await PagingHelper.ToPagedResponseAsync<RawIngestRecord, RawRecordDto>(
            query,
            q => q.OrderBy(x => x.ExternalId).ThenByDescending(x => x.ReceivedAt),
            request.PageNumber,
            request.PageSize,
            ct);

        var batchIds = result.Data?
            .Where(x => x.BatchId.HasValue)
            .Select(x => x.BatchId!.Value)
            .Distinct()
            .ToList() ?? [];
        if (batchIds.Count > 0)
        {
            var versions = await uow.Repository<RawIngestBatch>()
                .GetQueryable(x => batchIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.Version, ct);
            foreach (var record in result.Data!)
                record.BatchVersion = record.BatchId.HasValue ? versions.GetValueOrDefault(record.BatchId.Value) : null;
        }

        return result;
    }
}

internal static class ExternalPushScope
{
    public const string ConnectorType = "external_push";
    public const string ConnectionName = "External raw ingestion";
    private const int MaxIdentifierLength = 64;

    public static (Error? Error, string Source, string DataType) Validate(
        string? tenantCode, string? source, string? dataType, ITenantContext tenantContext)
    {
        if (string.IsNullOrWhiteSpace(tenantCode)
            || string.IsNullOrWhiteSpace(tenantContext.TenantId)
            || !string.Equals(tenantCode, tenantContext.TenantCode, StringComparison.OrdinalIgnoreCase))
            return (new Error(ErrorCode.TenantNotFound, "Thiếu hoặc không hợp lệ header X-Tenant-ID."), "", "");

        var normalizedSource = source?.Trim().ToLowerInvariant();
        var normalizedDataType = dataType?.Trim().ToLowerInvariant();
        if (!IsValidIdentifier(normalizedSource) || !IsValidIdentifier(normalizedDataType))
            return (new Error(ErrorCode.FieldDataInvalid,
                "Source và dataType chỉ được chứa chữ, số, dấu chấm, gạch dưới hoặc gạch ngang."), "", "");

        return (null, normalizedSource!, normalizedDataType!);
    }

    public static Task LockAsync(IApplicationUnitOfWork uow, ITenantContext tenantContext)
        => uow.ExecuteSqlCommandAsync(
            "SELECT pg_advisory_xact_lock(hashtext({0}))",
            $"external-raw-ingest:{tenantContext.TenantId}");

    public static Task<Connection?> FindConnectionAsync(IApplicationUnitOfWork uow, CancellationToken ct)
        => uow.Repository<Connection>().GetQueryable(x =>
                !x.IsDeleted
                && x.ConnectorType == ConnectorType
                && x.Name == ConnectionName)
            .FirstOrDefaultAsync(ct);

    public static async Task<DataDataset?> FindDatasetAsync(
        IApplicationUnitOfWork uow, string source, string dataType, CancellationToken ct)
    {
        var connection = await FindConnectionAsync(uow, ct);
        if (connection is null)
            return null;

        var datasetCode = DatasetCode(source, dataType);
        return await uow.Repository<DataDataset>().GetQueryable(x =>
                !x.IsDeleted
                && x.ConnectionId == connection.Id
                && x.Code == datasetCode)
            .FirstOrDefaultAsync(ct);
    }

    public static string DatasetCode(string source, string dataType) => $"{source}:{dataType}";

    public static Task<PagedResponse<RawIngestBatchDto>> ListBatchesAsync(
        IApplicationUnitOfWork uow, Guid datasetId, int pageNumber, int pageSize, CancellationToken ct)
        => PagingHelper.ToPagedResponseAsync<RawIngestBatch, RawIngestBatchDto>(
            uow.Repository<RawIngestBatch>().GetQueryable(x => x.DatasetId == datasetId && !x.IsDeleted),
            q => q.OrderByDescending(x => x.Version),
            pageNumber,
            pageSize,
            ct);

    public static async Task<BaseResult<DeleteRawRecordsResponse>> SoftDeleteFromBatchAsync(
        IApplicationUnitOfWork uow,
        DataDataset dataset,
        Guid batchId,
        Func<IQueryable<RawIngestRecord>, IQueryable<RawIngestRecord>>? narrow,
        string deletedBy,
        CancellationToken ct)
    {
        var batchRepository = uow.Repository<RawIngestBatch>();
        var batch = await batchRepository
            .GetQueryable(x => x.Id == batchId && x.DatasetId == dataset.Id && !x.IsDeleted)
            .FirstOrDefaultAsync(ct);
        if (batch is null)
            return BaseResult<DeleteRawRecordsResponse>.Failure(
                new Error(ErrorCode.NotFound, "Batch not found"));

        var recordRepository = uow.Repository<RawIngestRecord>();
        var query = recordRepository.GetQueryable(x => x.BatchId == batch.Id && !x.IsDeleted);
        if (narrow is not null)
            query = narrow(query);
        var toDelete = await query.ToListAsync(ct);

        if (narrow is not null && toDelete.Count == 0)
            return BaseResult<DeleteRawRecordsResponse>.Failure(
                new Error(ErrorCode.NotFound, "Record not found in batch"));

        if (toDelete.Count > 0)
            await recordRepository.SoftDeleteRangeAsync(toDelete, deletedBy, ct);

        if (narrow is null)
        {
            batch.RecordCount = 0;
            await batchRepository.SoftDeleteAsync(batch, deletedBy, ct);
        }
        else
        {
            batch.RecordCount = Math.Max(0, batch.RecordCount - toDelete.Count);
            await batchRepository.UpdateAsync(batch, ct);
        }

        dataset.RowCount = Math.Max(0, dataset.RowCount - toDelete.Count);
        await uow.Repository<DataDataset>().UpdateAsync(dataset, ct);
        await uow.SaveChangesAsync();

        return BaseResult<DeleteRawRecordsResponse>.Ok(new DeleteRawRecordsResponse(
            dataset.Id,
            batch.Id,
            batch.Version,
            toDelete.Count,
            batch.RecordCount));
    }

    private static bool IsValidIdentifier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxIdentifierLength)
            return false;

        return value.All(character =>
            char.IsAsciiLetterOrDigit(character)
            || character is '.' or '_' or '-');
    }
}

public class IngestExternalRawDataHandler(
    IApplicationUnitOfWork uow,
    ITenantContext tenantContext)
    : IRequestHandler<IngestExternalRawDataCommand, BaseResult<IngestRawRecordsResponse>>
{
    private const int MaxRecordsPerBatch = 500;
    private const int MaxExternalIdLength = 512;

    public async Task<BaseResult<IngestRawRecordsResponse>> Handle(
        IngestExternalRawDataCommand command,
        CancellationToken ct)
    {
        var (scopeError, source, dataType) = ExternalPushScope.Validate(
            command.TenantCode, command.Source, command.DataType, tenantContext);
        if (scopeError is not null)
            return BaseResult<IngestRawRecordsResponse>.Failure(scopeError);

        var records = command.Request?.Records;
        if (records is null || records.Count == 0 || records.Count > MaxRecordsPerBatch)
            return BaseResult<IngestRawRecordsResponse>.Failure(
                new Error(ErrorCode.FieldDataInvalid, $"Lô dữ liệu phải có từ 1 đến {MaxRecordsPerBatch} bản ghi."));

        if (records.Any(record => record is null
            || (!string.IsNullOrWhiteSpace(record.ExternalId)
                && record.ExternalId.Trim().Length > MaxExternalIdLength)
            || string.IsNullOrWhiteSpace(record.Payload)))
        {
            return BaseResult<IngestRawRecordsResponse>.Failure(
                new Error(ErrorCode.FieldDataInvalid, "externalId nếu có tối đa 512 ký tự; mỗi bản ghi cần payload là chuỗi JSON."));
        }

        var explicitExternalIds = records
            .Where(record => !string.IsNullOrWhiteSpace(record.ExternalId))
            .Select(record => record.ExternalId!.Trim())
            .ToList();
        if (explicitExternalIds.Count != explicitExternalIds.Distinct(StringComparer.Ordinal).Count())
            return BaseResult<IngestRawRecordsResponse>.Failure(
                new Error(ErrorCode.FieldDataInvalid, "externalId được cung cấp không được trùng nhau trong cùng một lô."));

        var usedExternalIds = new HashSet<string>(explicitExternalIds, StringComparer.Ordinal);
        var resolvedExternalIds = records.Select(record =>
        {
            if (!string.IsNullOrWhiteSpace(record.ExternalId))
                return record.ExternalId.Trim();

            string generatedId;
            do
            {
                generatedId = Guid.NewGuid().ToString("N");
            }
            while (!usedExternalIds.Add(generatedId));

            return generatedId;
        }).ToList();

        var parsedPayloads = new List<Dictionary<string, object?>>(records.Count);
        for (var index = 0; index < records.Count; index++)
        {
            try
            {
                parsedPayloads.Add(ParsePayload(records[index].Payload));
            }
            catch (JsonException)
            {
                return BaseResult<IngestRawRecordsResponse>.Failure(
                    new Error(ErrorCode.FieldDataInvalid, $"Payload của bản ghi thứ {index + 1} phải là JSON object hợp lệ."));
            }
        }

        await using var transaction = await uow.BeginTransactionAsync();
        await ExternalPushScope.LockAsync(uow, tenantContext);

        var connection = await ExternalPushScope.FindConnectionAsync(uow, ct);
        if (connection is null)
        {
            connection = new Connection
            {
                Id = Guid.NewGuid(),
                Name = ExternalPushScope.ConnectionName,
                ConnectorType = ExternalPushScope.ConnectorType,
                CredentialRef = "keycloak-service-account:data-sync-ingest",
                SyncEnabled = false,
                SyncFrequencyMinutes = 0,
                HealthStatus = "healthy",
                LastSyncStatus = "push",
            };
            await uow.Repository<Connection>().AddAsync(connection, ct);
        }

        var datasetCode = ExternalPushScope.DatasetCode(source, dataType);
        var datasetRepository = uow.Repository<DataDataset>();
        var dataset = await datasetRepository.GetQueryable(x =>
                !x.IsDeleted
                && x.ConnectionId == connection.Id
                && x.Code == datasetCode)
            .FirstOrDefaultAsync(ct);
        var isNewDataset = dataset is null;

        if (dataset is null)
        {
            dataset = new DataDataset
            {
                Id = Guid.NewGuid(),
                ConnectionId = connection.Id,
                Code = datasetCode,
                Name = $"{source} / {dataType}",
                Kind = "external_json",
                ExternalRef = datasetCode,
            };
            await datasetRepository.AddAsync(dataset, ct);
        }
        else if (!dataset.IsEnabled)
        {
            return BaseResult<IngestRawRecordsResponse>.Failure(
                new Error(ErrorCode.AccessDenied, "Dataset này đã bị tắt."));
        }

        var batchRepository = uow.Repository<RawIngestBatch>();
        var recordRepository = uow.Repository<RawIngestRecord>();
        var receivedAt = DateTimeOffset.UtcNow;
        RawIngestBatch batch;
        var existingByExternalId = new Dictionary<string, RawIngestRecord>(StringComparer.Ordinal);

        if (command.Request!.BatchId is { } requestedBatchId)
        {
            var existingBatch = isNewDataset
                ? null
                : await batchRepository
                    .GetQueryable(x => x.Id == requestedBatchId && x.DatasetId == dataset.Id && !x.IsDeleted)
                    .FirstOrDefaultAsync(ct);
            if (existingBatch is null)
                return BaseResult<IngestRawRecordsResponse>.Failure(
                    new Error(ErrorCode.NotFound, "Batch not found"));

            batch = existingBatch;
            if (explicitExternalIds.Count > 0)
            {
                existingByExternalId = (await recordRepository
                        .GetQueryable(x => x.BatchId == batch.Id
                            && !x.IsDeleted
                            && explicitExternalIds.Contains(x.ExternalId))
                        .ToListAsync(ct))
                    .ToDictionary(x => x.ExternalId, StringComparer.Ordinal);
            }
        }
        else
        {
            var lastVersion = isNewDataset
                ? 0
                : await batchRepository
                    .GetQueryable(x => x.DatasetId == dataset.Id)
                    .MaxAsync(x => (int?)x.Version, ct) ?? 0;

            batch = new RawIngestBatch
            {
                Id = Guid.NewGuid(),
                DatasetId = dataset.Id,
                ConnectionId = connection.Id,
                Version = lastVersion + 1,
                ReceivedAt = receivedAt,
            };
            await batchRepository.AddAsync(batch, ct);
        }

        var toAdd = new List<RawIngestRecord>();
        var toUpdate = new List<RawIngestRecord>();
        for (var index = 0; index < records.Count; index++)
        {
            var externalId = resolvedExternalIds[index];
            if (existingByExternalId.TryGetValue(externalId, out var existing))
            {
                existing.Payload = parsedPayloads[index];
                existing.ReceivedAt = receivedAt;
                existing.Processed = false;
                existing.ProcessedAt = null;
                existing.ErrorMessage = null;
                toUpdate.Add(existing);
            }
            else
            {
                toAdd.Add(new RawIngestRecord
                {
                    Id = Guid.NewGuid(),
                    DatasetId = dataset.Id,
                    ConnectionId = connection.Id,
                    BatchId = batch.Id,
                    ExternalId = externalId,
                    Payload = parsedPayloads[index],
                    ReceivedAt = receivedAt,
                });
            }
        }

        if (toAdd.Count > 0)
            await recordRepository.AddRangeAsync(toAdd, ct);
        if (toUpdate.Count > 0)
            await recordRepository.UpdateRangeAsync(toUpdate, ct);

        batch.RecordCount += toAdd.Count;
        if (command.Request.BatchId.HasValue)
            await batchRepository.UpdateAsync(batch, ct);

        var totalBeforeBatch = isNewDataset
            ? 0
            : await recordRepository
                .GetQueryable(x => x.DatasetId == dataset.Id && !x.IsDeleted)
                .CountAsync(ct);

        dataset.RowCount = totalBeforeBatch + toAdd.Count;
        dataset.LastSyncedAt = receivedAt;
        dataset.LastSyncStatus = "success";
        if (!isNewDataset)
            await datasetRepository.UpdateAsync(dataset, ct);

        await uow.SaveChangesAsync();
        await transaction.CommitAsync(ct);

        return BaseResult<IngestRawRecordsResponse>.Ok(new IngestRawRecordsResponse(
            dataset.Id,
            batch.Id,
            batch.Version,
            records.Count,
            toAdd.Count,
            toUpdate.Count));
    }

    private static Dictionary<string, object?> ParsePayload(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new JsonException("Payload root must be a JSON object.");

        return ParsePayloadObject(document.RootElement);
    }

    private static Dictionary<string, object?> ParsePayloadObject(JsonElement element)
    {
        var result = new Dictionary<string, object?>();
        foreach (var property in element.EnumerateObject())
            result[property.Name] = ParsePayloadValue(property.Value);

        return result;
    }

    private static object? ParsePayloadValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => ParsePayloadObject(value),
        JsonValueKind.Array => value.EnumerateArray().Select(ParsePayloadValue).ToList(),
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => ParsePayloadNumber(value),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    private static object ParsePayloadNumber(JsonElement number)
    {
        if (number.TryGetInt64(out var longValue))
            return longValue;
        if (number.TryGetDecimal(out var decimalValue))
            return decimalValue;
        return number.GetDouble();
    }
}

public class GetExternalRawBatchesHandler(
    IApplicationUnitOfWork uow,
    ITenantContext tenantContext)
    : IRequestHandler<GetExternalRawBatchesQuery, PagedResponse<RawIngestBatchDto>>
{
    public async Task<PagedResponse<RawIngestBatchDto>> Handle(GetExternalRawBatchesQuery request, CancellationToken ct)
    {
        var (scopeError, source, dataType) = ExternalPushScope.Validate(
            request.TenantCode, request.Source, request.DataType, tenantContext);
        if (scopeError is not null)
            return PagedResponse<RawIngestBatchDto>.Failure(scopeError);

        var dataset = await ExternalPushScope.FindDatasetAsync(uow, source, dataType, ct);
        if (dataset is null)
            return PagedResponse<RawIngestBatchDto>.Failure(new Error(ErrorCode.NotFound, "Dataset not found"));

        return await ExternalPushScope.ListBatchesAsync(uow, dataset.Id, request.PageNumber, request.PageSize, ct);
    }
}

public class DeleteExternalRawDataHandler(
    IApplicationUnitOfWork uow,
    ITenantContext tenantContext)
    : IRequestHandler<DeleteExternalRawDataCommand, BaseResult<DeleteRawRecordsResponse>>
{
    private const int MaxExternalIdLength = 512;

    public async Task<BaseResult<DeleteRawRecordsResponse>> Handle(
        DeleteExternalRawDataCommand command,
        CancellationToken ct)
    {
        var (scopeError, source, dataType) = ExternalPushScope.Validate(
            command.TenantCode, command.Source, command.DataType, tenantContext);
        if (scopeError is not null)
            return BaseResult<DeleteRawRecordsResponse>.Failure(scopeError);

        if (command.BatchId == Guid.Empty)
            return BaseResult<DeleteRawRecordsResponse>.Failure(
                new Error(ErrorCode.FieldDataInvalid, "batchId là bắt buộc."));

        var externalId = command.ExternalId?.Trim();
        if (command.ExternalId is not null
            && (string.IsNullOrEmpty(externalId) || externalId.Length > MaxExternalIdLength))
            return BaseResult<DeleteRawRecordsResponse>.Failure(
                new Error(ErrorCode.FieldDataInvalid, "externalId là bắt buộc và tối đa 512 ký tự."));

        await using var transaction = await uow.BeginTransactionAsync();
        await ExternalPushScope.LockAsync(uow, tenantContext);

        var dataset = await ExternalPushScope.FindDatasetAsync(uow, source, dataType, ct);
        if (dataset is null)
            return BaseResult<DeleteRawRecordsResponse>.Failure(
                new Error(ErrorCode.NotFound, "Dataset not found"));

        var result = await ExternalPushScope.SoftDeleteFromBatchAsync(
            uow,
            dataset,
            command.BatchId,
            externalId is null ? null : q => q.Where(x => x.ExternalId == externalId),
            "integration",
            ct);
        if (result.Success)
            await transaction.CommitAsync(ct);

        return result;
    }
}

public class GetDatasetBatchesHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetDatasetBatchesQuery, PagedResponse<RawIngestBatchDto>>
{
    public async Task<PagedResponse<RawIngestBatchDto>> Handle(GetDatasetBatchesQuery request, CancellationToken ct)
    {
        var dataset = await uow.Repository<DataDataset>().GetByIdAsync(request.DatasetId, ct);
        if (dataset is null || dataset.IsDeleted)
            return PagedResponse<RawIngestBatchDto>.Failure(new Error(ErrorCode.NotFound, "Dataset not found"));

        return await ExternalPushScope.ListBatchesAsync(uow, dataset.Id, request.PageNumber, request.PageSize, ct);
    }
}

public class DeleteDatasetBatchHandler(
    IApplicationUnitOfWork uow,
    ITenantContext tenantContext,
    IAuthenticatedUserService currentUser,
    IAuditLogService audit)
    : IRequestHandler<DeleteDatasetBatchCommand, BaseResult<DeleteRawRecordsResponse>>
{
    public async Task<BaseResult<DeleteRawRecordsResponse>> Handle(DeleteDatasetBatchCommand request, CancellationToken ct)
    {
        await using var transaction = await uow.BeginTransactionAsync();
        await ExternalPushScope.LockAsync(uow, tenantContext);

        var dataset = await uow.Repository<DataDataset>()
            .GetQueryable(x => x.Id == request.DatasetId && !x.IsDeleted)
            .FirstOrDefaultAsync(ct);
        if (dataset is null)
            return BaseResult<DeleteRawRecordsResponse>.Failure(new Error(ErrorCode.NotFound, "Dataset not found"));

        var recordId = request.RecordId;
        var result = await ExternalPushScope.SoftDeleteFromBatchAsync(
            uow,
            dataset,
            request.BatchId,
            recordId is null ? null : q => q.Where(x => x.Id == recordId.Value),
            string.IsNullOrWhiteSpace(currentUser.UserName) ? "tenant" : currentUser.UserName,
            ct);
        if (!result.Success)
            return result;

        await transaction.CommitAsync(ct);

        await audit.WriteAsync(
            recordId is null ? "dataset.batch_deleted" : "dataset.batch_record_deleted",
            "raw_ingest_batches",
            request.BatchId.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["datasetId"] = dataset.Id.ToString(),
                ["datasetCode"] = dataset.Code,
                ["version"] = result.Data.Version,
                ["recordId"] = recordId?.ToString(),
                ["deleted"] = result.Data.Deleted,
            });

        return result;
    }
}

public class TriggerDatasetSyncHandler(
    IApplicationUnitOfWork uow,
    ISyncRunner runner,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<TriggerDatasetSyncCommand, BaseResult<SyncRunResultDto>>
{
    public async Task<BaseResult<SyncRunResultDto>> Handle(TriggerDatasetSyncCommand request, CancellationToken ct)
    {
        var dataset = await uow.Repository<DataDataset>()
            .GetQueryable(x => x.Id == request.DatasetId)
            .FirstOrDefaultAsync(ct);
        if (dataset is null || dataset.IsDeleted)
            return BaseResult<SyncRunResultDto>.Failure(new Error(ErrorCode.NotFound, "Dataset not found"));

        var connection = await uow.Repository<Connection>()
            .GetQueryable(x => x.Id == dataset.ConnectionId)
            .FirstOrDefaultAsync(ct);
        if (connection is null || connection.IsDeleted)
            return BaseResult<SyncRunResultDto>.Failure(new Error(ErrorCode.NotFound, "Connection not found"));

        if (!ConnectionAuthGate.IsConnected(connection))
            return BaseResult<SyncRunResultDto>.Failure(
                new Error(ErrorCode.BadRequest, ConnectionAuthGate.NotConnectedMessage));

        var summary = await runner.RunAsync(new SyncRunRequest(dataset.ConnectionId, [dataset.Id], "manual"), ct);

        await audit.WriteAsync(
            "dataset.sync_triggered",
            "data_datasets",
            dataset.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["code"] = dataset.Code,
                ["name"] = dataset.Name,
                ["connectionId"] = dataset.ConnectionId.ToString(),
                ["datasetsSynced"] = summary.DatasetsSynced,
                ["recordsProcessed"] = summary.RecordsProcessed,
                ["success"] = summary.Success,
            });

        return BaseResult<SyncRunResultDto>.Ok(new SyncRunResultDto
        {
            JobIds = summary.JobIds.ToList(),
            RecordsProcessed = summary.RecordsProcessed,
            DatasetsSynced = summary.DatasetsSynced,
            Success = summary.Success,
        });
    }
}

public class SetDatasetDepartmentsHandler(
    IApplicationUnitOfWork uow,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<SetDatasetDepartmentsCommand, BaseResult<DatasetDto>>
{
    public async Task<BaseResult<DatasetDto>> Handle(SetDatasetDepartmentsCommand request, CancellationToken ct)
    {
        var datasetRepo = uow.Repository<DataDataset>();
        var dataset = await datasetRepo.GetByIdAsync(request.DatasetId, ct);
        if (dataset is null || dataset.IsDeleted)
            return BaseResult<DatasetDto>.Failure(new Error(ErrorCode.NotFound, "Dataset not found"));

        var invalid = request.DepartmentCodes
            .Where(c => !DepartmentEnums.IsValid(c))
            .Distinct()
            .ToList();
        if (invalid.Count > 0)
            return BaseResult<DatasetDto>.Failure(new Error(
                ErrorCode.FieldDataInvalid,
                $"Phòng ban không hợp lệ: {string.Join(", ", invalid)}."));

        var targetCodes = request.DepartmentCodes
            .Select(DepartmentEnums.Normalize)
            .Where(c => c is not null)
            .Select(c => c!)
            .Distinct()
            .ToList();

        var assignmentRepo = uow.Repository<DatasetDepartmentAssignment>();
        var existing = await assignmentRepo
            .GetQueryable(x => x.DatasetId == dataset.Id)
            .ToListAsync(ct);

        var toRemove = existing.Where(x => !targetCodes.Contains(x.DepartmentCode)).ToList();
        var toAdd = targetCodes
            .Where(code => existing.All(x => x.DepartmentCode != code))
            .Select(code => new DatasetDepartmentAssignment
            {
                Id = Guid.NewGuid(),
                DatasetId = dataset.Id,
                DepartmentCode = code,
            })
            .ToList();

        if (toRemove.Count > 0)
            await assignmentRepo.DeleteRangeAsync(toRemove, ct);
        if (toAdd.Count > 0)
            await assignmentRepo.AddRangeAsync(toAdd, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "dataset.departments_updated",
            "data_datasets",
            dataset.Id.ToString(),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["code"] = dataset.Code,
                ["name"] = dataset.Name,
                ["departmentCodes"] = targetCodes.OrderBy(c => c).ToArray(),
            });

        return BaseResult<DatasetDto>.Ok(new DatasetDto
        {
            Id = dataset.Id,
            ConnectionId = dataset.ConnectionId,
            Code = dataset.Code,
            Name = dataset.Name,
            Kind = dataset.Kind,
            ExternalRef = dataset.ExternalRef,
            Columns = dataset.Columns,
            RowCount = dataset.RowCount,
            LastSyncedAt = dataset.LastSyncedAt,
            LastSyncStatus = dataset.LastSyncStatus,
            IsEnabled = dataset.IsEnabled,
            DepartmentCodes = targetCodes.OrderBy(c => c).ToList(),
        });
    }
}

public class BulkSetDatasetDepartmentsHandler(
    IApplicationUnitOfWork uow,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<BulkSetDatasetDepartmentsCommand, BaseResult<BulkSetDatasetDepartmentsResponse>>
{
    private const int MaxDatasets = 500;

    public async Task<BaseResult<BulkSetDatasetDepartmentsResponse>> Handle(
        BulkSetDatasetDepartmentsCommand request,
        CancellationToken ct)
    {
        var mode = request.Mode?.Trim().ToLowerInvariant();
        if (mode is not ("add" or "remove" or "replace"))
            return BaseResult<BulkSetDatasetDepartmentsResponse>.Failure(new Error(
                ErrorCode.FieldDataInvalid, "mode phải là add, remove hoặc replace."));

        var datasetIds = (request.DatasetIds ?? []).Distinct().ToList();
        if (datasetIds.Count == 0 || datasetIds.Count > MaxDatasets)
            return BaseResult<BulkSetDatasetDepartmentsResponse>.Failure(new Error(
                ErrorCode.FieldDataInvalid, $"Chọn từ 1 đến {MaxDatasets} dataset."));

        var invalid = (request.DepartmentCodes ?? [])
            .Where(c => !DepartmentEnums.IsValid(c))
            .Distinct()
            .ToList();
        if (invalid.Count > 0)
            return BaseResult<BulkSetDatasetDepartmentsResponse>.Failure(new Error(
                ErrorCode.FieldDataInvalid,
                $"Phòng ban không hợp lệ: {string.Join(", ", invalid)}."));

        var codes = (request.DepartmentCodes ?? [])
            .Select(DepartmentEnums.Normalize)
            .Where(c => c is not null)
            .Select(c => c!)
            .Distinct()
            .ToList();
        if (codes.Count == 0 && mode != "replace")
            return BaseResult<BulkSetDatasetDepartmentsResponse>.Failure(new Error(
                ErrorCode.FieldDataInvalid, "Chọn ít nhất một phòng ban."));

        var foundIds = await uow.Repository<DataDataset>()
            .GetQueryable(x => datasetIds.Contains(x.Id) && !x.IsDeleted)
            .Select(x => x.Id)
            .ToListAsync(ct);
        if (foundIds.Count != datasetIds.Count)
            return BaseResult<BulkSetDatasetDepartmentsResponse>.Failure(new Error(
                ErrorCode.NotFound, "Một số dataset không tồn tại hoặc đã bị xóa."));

        var assignmentRepo = uow.Repository<DatasetDepartmentAssignment>();
        var existing = await assignmentRepo
            .GetQueryable(x => datasetIds.Contains(x.DatasetId))
            .ToListAsync(ct);

        var toRemove = mode switch
        {
            "remove" => existing.Where(x => codes.Contains(x.DepartmentCode)).ToList(),
            "replace" => existing.Where(x => !codes.Contains(x.DepartmentCode)).ToList(),
            _ => [],
        };

        var toAdd = mode == "remove"
            ? []
            : datasetIds
                .SelectMany(datasetId => codes
                    .Where(code => !existing.Any(x => x.DatasetId == datasetId && x.DepartmentCode == code))
                    .Select(code => new DatasetDepartmentAssignment
                    {
                        Id = Guid.NewGuid(),
                        DatasetId = datasetId,
                        DepartmentCode = code,
                    }))
                .ToList();

        if (toRemove.Count > 0)
            await assignmentRepo.DeleteRangeAsync(toRemove, ct);
        if (toAdd.Count > 0)
            await assignmentRepo.AddRangeAsync(toAdd, ct);
        await uow.SaveChangesAsync();

        await audit.WriteAsync(
            "dataset.departments_bulk_updated",
            "data_datasets",
            string.Join(",", datasetIds.Take(20)),
            "tenant",
            tenantContext.TenantId,
            input: new Dictionary<string, object?>
            {
                ["mode"] = mode,
                ["datasetCount"] = datasetIds.Count,
                ["datasetIds"] = datasetIds.Select(id => id.ToString()).ToArray(),
                ["departmentCodes"] = codes.OrderBy(c => c).ToArray(),
                ["added"] = toAdd.Count,
                ["removed"] = toRemove.Count,
            });

        return BaseResult<BulkSetDatasetDepartmentsResponse>.Ok(
            new BulkSetDatasetDepartmentsResponse(datasetIds.Count, toAdd.Count, toRemove.Count));
    }
}

public class GetSyncJobsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetSyncJobsQuery, PagedResponse<SyncJobDto>>
{
    public async Task<PagedResponse<SyncJobDto>> Handle(GetSyncJobsQuery request, CancellationToken ct)
    {
        var jobRepo = uow.Repository<SyncJob>();
        var query = jobRepo.GetQueryable();

        if (request.ConnectionId.HasValue)
            query = query.Where(x => x.ConnectionId == request.ConnectionId.Value);
        if (request.DatasetId.HasValue)
            query = query.Where(x => x.DatasetId == request.DatasetId.Value);
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(x => x.Status == request.Status);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.StartedAt)
            .ThenByDescending(x => x.Created)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResponse<SyncJobDto>
        {
            Success = true,
            Data = await BuildDtosAsync(uow, items, ct),
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            TotalItems = total,
            TotalPages = (int)Math.Ceiling(total / (double)request.PageSize),
        };
    }

    internal static async Task<List<SyncJobDto>> BuildDtosAsync(
        IApplicationUnitOfWork uow, List<SyncJob> items, CancellationToken ct)
    {
        var connectionIds = items.Select(x => x.ConnectionId).Distinct().ToList();
        var connectionNames = (await uow.Repository<Connection>()
                .GetQueryable(x => connectionIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name })
                .ToListAsync(ct))
            .ToDictionary(x => x.Id, x => x.Name);

        var datasetIds = items.Where(x => x.DatasetId.HasValue).Select(x => x.DatasetId!.Value).Distinct().ToList();
        var datasetNames = new Dictionary<Guid, string>();
        if (datasetIds.Count > 0)
        {
            datasetNames = (await uow.Repository<DataDataset>()
                    .GetQueryable(x => datasetIds.Contains(x.Id))
                    .Select(x => new { x.Id, x.Name })
                    .ToListAsync(ct))
                .ToDictionary(x => x.Id, x => x.Name);
        }

        return items.Select(job => new SyncJobDto
        {
            Id = job.Id,
            ConnectionId = job.ConnectionId,
            ConnectionName = connectionNames.GetValueOrDefault(job.ConnectionId),
            DatasetId = job.DatasetId,
            DatasetName = job.DatasetId.HasValue ? datasetNames.GetValueOrDefault(job.DatasetId.Value) : null,
            JobType = job.JobType,
            TargetEntity = job.TargetEntity,
            Status = job.Status,
            TriggeredBy = job.TriggeredBy,
            StartedAt = job.StartedAt,
            CompletedAt = job.CompletedAt,
            DurationMs = job.StartedAt.HasValue && job.CompletedAt.HasValue
                ? (long)(job.CompletedAt.Value - job.StartedAt.Value).TotalMilliseconds
                : null,
            RecordsProcessed = job.RecordsProcessed,
            RecordsCreated = job.RecordsCreated,
            RecordsUpdated = job.RecordsUpdated,
            RecordsDeleted = job.RecordsDeleted,
            ErrorsCount = job.ErrorsCount,
            ErrorMessage = job.ErrorMessage,
        }).ToList();
    }
}

public class GetSyncJobByIdHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetSyncJobByIdQuery, BaseResult<SyncJobDto>>
{
    public async Task<BaseResult<SyncJobDto>> Handle(GetSyncJobByIdQuery request, CancellationToken ct)
    {
        var job = await uow.Repository<SyncJob>().GetByIdAsync(request.Id, ct);
        if (job is null)
            return BaseResult<SyncJobDto>.Failure(new Error(ErrorCode.NotFound, "Sync job not found"));

        var dtos = await GetSyncJobsHandler.BuildDtosAsync(uow, [job], ct);
        return BaseResult<SyncJobDto>.Ok(dtos[0]);
    }
}
