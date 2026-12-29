using AppCore.Application.Features.Connections;
using AppCore.Application.Features.DataHub;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class DataHubEndpoints : EndpointGroupBase
{
    public override string GroupName => "data-hub";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(Datasets, "datasets");
        builder.MapGet(DatasetFacets, "datasets/facets");
        builder.MapGet(DatasetRecords, "datasets/{id:guid}/records");
        builder.MapGet(DatasetBatches, "datasets/{id:guid}/batches");
        builder.MapDelete(DeleteDatasetBatch, "datasets/{id:guid}/batches/{batchId:guid}");
        builder.MapDelete(DeleteDatasetBatchRecord, "datasets/{id:guid}/batches/{batchId:guid}/records/{recordId:guid}");
        builder.MapPost(IngestExternalRawData, "ingest/{source}/{dataType}/batch");
        builder.MapGet(ExternalRawDataBatches, "ingest/{source}/{dataType}/batches");
        builder.MapDelete(DeleteExternalRawDataBatch, "ingest/{source}/{dataType}/batches/{batchId:guid}");
        builder.MapDelete(DeleteExternalRawDataItem, "ingest/{source}/{dataType}/batches/{batchId:guid}/records/{externalId}");
        builder.MapPost(TriggerDatasetSync, "datasets/{id:guid}/sync");
        builder.MapPut(SetDatasetDepartments, "datasets/{id:guid}/departments");
        builder.MapPut(BulkSetDatasetDepartments, "datasets/departments");
        builder.MapGet(SyncJobs, "sync-jobs");
        builder.MapGet(SyncJobById, "sync-jobs/{id:guid}");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<PagedResponse<DatasetDto>> Datasets(
        IMediator mediator,
        int pageNumber = 1,
        int pageSize = 50,
        Guid? connectionId = null,
        string? departmentCode = null,
        string? search = null,
        string? source = null,
        string? dataType = null,
        string? status = null,
        DateTimeOffset? syncedFrom = null,
        DateTimeOffset? syncedTo = null,
        string? sortBy = null,
        bool sortDesc = false,
        CancellationToken ct = default)
        => await mediator.Send<GetDatasetsQuery, PagedResponse<DatasetDto>>(new GetDatasetsQuery
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            ConnectionId = connectionId,
            DepartmentCode = departmentCode,
            Search = search,
            Source = source,
            DataType = dataType,
            Status = status,
            SyncedFrom = syncedFrom,
            SyncedTo = syncedTo,
            SortBy = sortBy,
            SortDesc = sortDesc,
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<DatasetFacetsDto>> DatasetFacets(
        IMediator mediator,
        Guid? connectionId = null,
        CancellationToken ct = default)
        => await mediator.Send<GetDatasetFacetsQuery, BaseResult<DatasetFacetsDto>>(
            new GetDatasetFacetsQuery { ConnectionId = connectionId }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<PagedResponse<RawRecordDto>> DatasetRecords(
        IMediator mediator,
        Guid id,
        int pageNumber = 1,
        int pageSize = 20,
        string? search = null,
        Guid? batchId = null,
        CancellationToken ct = default)
        => await mediator.Send<GetDatasetRecordsQuery, PagedResponse<RawRecordDto>>(new GetDatasetRecordsQuery
        {
            DatasetId = id,
            PageNumber = pageNumber,
            PageSize = pageSize,
            Search = search,
            BatchId = batchId,
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<PagedResponse<RawIngestBatchDto>> DatasetBatches(
        IMediator mediator,
        Guid id,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
        => await mediator.Send<GetDatasetBatchesQuery, PagedResponse<RawIngestBatchDto>>(new GetDatasetBatchesQuery
        {
            DatasetId = id,
            PageNumber = pageNumber,
            PageSize = pageSize,
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<DeleteRawRecordsResponse>> DeleteDatasetBatch(
        IMediator mediator,
        Guid id,
        Guid batchId,
        CancellationToken ct = default)
        => await mediator.Send<DeleteDatasetBatchCommand, BaseResult<DeleteRawRecordsResponse>>(
            new DeleteDatasetBatchCommand { DatasetId = id, BatchId = batchId }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<DeleteRawRecordsResponse>> DeleteDatasetBatchRecord(
        IMediator mediator,
        Guid id,
        Guid batchId,
        Guid recordId,
        CancellationToken ct = default)
        => await mediator.Send<DeleteDatasetBatchCommand, BaseResult<DeleteRawRecordsResponse>>(
            new DeleteDatasetBatchCommand { DatasetId = id, BatchId = batchId, RecordId = recordId }, ct);

    [RequireRole(SystemRoleTypes.Integration.RawDataIngest)]
    public async Task<BaseResult<IngestRawRecordsResponse>> IngestExternalRawData(
        IMediator mediator,
        string source,
        string dataType,
        [FromHeader(Name = "X-Tenant-ID")] string tenantCode,
        IngestRawRecordsRequest request,
        CancellationToken ct = default)
        => await mediator.Send<IngestExternalRawDataCommand, BaseResult<IngestRawRecordsResponse>>(
            new IngestExternalRawDataCommand
            {
                Source = source,
                DataType = dataType,
                TenantCode = tenantCode,
                Request = request,
            }, ct);

    [RequireRole(SystemRoleTypes.Integration.RawDataIngest)]
    public async Task<PagedResponse<RawIngestBatchDto>> ExternalRawDataBatches(
        IMediator mediator,
        string source,
        string dataType,
        [FromHeader(Name = "X-Tenant-ID")] string tenantCode,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
        => await mediator.Send<GetExternalRawBatchesQuery, PagedResponse<RawIngestBatchDto>>(
            new GetExternalRawBatchesQuery
            {
                Source = source,
                DataType = dataType,
                TenantCode = tenantCode,
                PageNumber = pageNumber,
                PageSize = pageSize,
            }, ct);

    [RequireRole(SystemRoleTypes.Integration.RawDataIngest)]
    public async Task<BaseResult<DeleteRawRecordsResponse>> DeleteExternalRawDataBatch(
        IMediator mediator,
        string source,
        string dataType,
        Guid batchId,
        [FromHeader(Name = "X-Tenant-ID")] string tenantCode,
        CancellationToken ct = default)
        => await mediator.Send<DeleteExternalRawDataCommand, BaseResult<DeleteRawRecordsResponse>>(
            new DeleteExternalRawDataCommand
            {
                Source = source,
                DataType = dataType,
                TenantCode = tenantCode,
                BatchId = batchId,
            }, ct);

    [RequireRole(SystemRoleTypes.Integration.RawDataIngest)]
    public async Task<BaseResult<DeleteRawRecordsResponse>> DeleteExternalRawDataItem(
        IMediator mediator,
        string source,
        string dataType,
        Guid batchId,
        string externalId,
        [FromHeader(Name = "X-Tenant-ID")] string tenantCode,
        CancellationToken ct = default)
        => await mediator.Send<DeleteExternalRawDataCommand, BaseResult<DeleteRawRecordsResponse>>(
            new DeleteExternalRawDataCommand
            {
                Source = source,
                DataType = dataType,
                TenantCode = tenantCode,
                BatchId = batchId,
                ExternalId = externalId,
            }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SyncRunResultDto>> TriggerDatasetSync(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<TriggerDatasetSyncCommand, BaseResult<SyncRunResultDto>>(
            new TriggerDatasetSyncCommand { DatasetId = id }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<DatasetDto>> SetDatasetDepartments(
        IMediator mediator,
        Guid id,
        SetDatasetDepartmentsCommand command,
        CancellationToken ct = default)
    {
        command.DatasetId = id;
        return await mediator.Send<SetDatasetDepartmentsCommand, BaseResult<DatasetDto>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<BulkSetDatasetDepartmentsResponse>> BulkSetDatasetDepartments(
        IMediator mediator,
        BulkSetDatasetDepartmentsCommand command,
        CancellationToken ct = default)
        => await mediator.Send<BulkSetDatasetDepartmentsCommand, BaseResult<BulkSetDatasetDepartmentsResponse>>(command, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<PagedResponse<SyncJobDto>> SyncJobs(
        IMediator mediator,
        int pageNumber = 1,
        int pageSize = 20,
        Guid? connectionId = null,
        Guid? datasetId = null,
        string? status = null,
        CancellationToken ct = default)
        => await mediator.Send<GetSyncJobsQuery, PagedResponse<SyncJobDto>>(new GetSyncJobsQuery
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            ConnectionId = connectionId,
            DatasetId = datasetId,
            Status = status,
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SyncJobDto>> SyncJobById(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<GetSyncJobByIdQuery, BaseResult<SyncJobDto>>(new GetSyncJobByIdQuery { Id = id }, ct);
}
