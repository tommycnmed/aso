using AppCore.Application.Features.Connections;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services;

public sealed class SyncRunner(
    IApplicationUnitOfWork uow,
    IDataConnectorRegistry registry,
    IQueuePublisher publisher,
    ILogger<SyncRunner> logger) : ISyncRunner
{
    private const int MaxRowsPerDataset = 500;
    private const string StatusSuccess = "success";
    private const string StatusFailed = "failed";
    private const string StatusRunning = "running";
    private const string StatusCompleted = "completed";

    public async Task<SyncRunSummary> RunAsync(SyncRunRequest request, CancellationToken ct = default)
    {
        var connection = await uow.Repository<Connection>().GetByIdAsync(request.ConnectionId, ct)
            ?? throw new InvalidOperationException("Không tìm thấy kết nối.");

        if (!ConnectionAuthGate.IsConnected(connection))
            throw new InvalidOperationException(ConnectionAuthGate.NotConnectedMessage);

        var connector = registry.Resolve(connection.ConnectorType)
            ?? throw new InvalidOperationException($"Chưa hỗ trợ loại connector '{connection.ConnectorType}'.");

        var datasets = await UpsertDatasetsAsync(connection, connector, request.DatasetIds, ct);
        if (datasets.Count == 0)
            throw new InvalidOperationException("Không tìm thấy dataset nào để đồng bộ.");

        var jobIds = new List<Guid>();
        var totalProcessed = 0;
        var failed = 0;

        foreach (var dataset in datasets)
        {
            var (jobId, processed, ok) = await SyncDatasetAsync(connection, connector, dataset, request.TriggeredBy, ct);
            jobIds.Add(jobId);
            totalProcessed += processed;
            if (!ok)
                failed++;
        }

        connection.LastSyncAt = DateTimeOffset.UtcNow;
        connection.LastSyncStatus = failed == 0 ? StatusSuccess : StatusFailed;
        connection.HealthStatus = failed == 0 ? "healthy" : "degraded";
        await uow.Repository<Connection>().UpdateAsync(connection, ct);
        await uow.SaveChangesAsync();

        var summary = new SyncRunSummary(jobIds, totalProcessed, datasets.Count, failed == 0);
        if (summary.Success)
            await PublishDatasetSyncedAsync(connection, datasets, ct);

        return summary;
    }

    private async Task PublishDatasetSyncedAsync(Connection connection, IReadOnlyList<DataDataset> datasets, CancellationToken ct)
    {
        try
        {
            await publisher.PublishAsync(ModelRefreshQueueNames.DatasetsSynced, new DatasetsSyncedMessage
            {
                TenantId = connection.TenantId,
                ConnectionId = connection.Id,
                DatasetIds = datasets.Select(d => d.Id).ToList(),
                SyncedAt = DateTimeOffset.UtcNow,
            }, cancellationToken: ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không phát được sự kiện dataset-synced cho connection {ConnectionId}.", connection.Id);
        }
    }

    private async Task<List<DataDataset>> UpsertDatasetsAsync(
        Connection connection,
        IDataConnector connector,
        IReadOnlyList<Guid>? datasetIds,
        CancellationToken ct)
    {
        var datasetRepo = uow.Repository<DataDataset>();
        var existing = await datasetRepo
            .GetQueryable(x => x.ConnectionId == connection.Id)
            .ToListAsync(ct);

        if (datasetIds is { Count: > 0 })
            return existing.Where(x => datasetIds.Contains(x.Id)).ToList();

        var discovered = await connector.DiscoverAsync(connection, ct);
        var byCode = existing.ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);
        var result = new List<DataDataset>(discovered.Count);
        var changed = false;

        foreach (var d in discovered)
        {
            if (byCode.TryGetValue(d.Code, out var current))
            {
                if (current.Name != d.Name || current.ExternalRef != d.ExternalRef)
                {
                    current.Name = d.Name;
                    current.ExternalRef = d.ExternalRef;
                    await datasetRepo.UpdateAsync(current, ct);
                    changed = true;
                }

                result.Add(current);
            }
            else
            {
                var fresh = new DataDataset
                {
                    Id = Guid.NewGuid(),
                    SubTenantId = connection.SubTenantId,
                    ConnectionId = connection.Id,
                    Code = d.Code,
                    Name = d.Name,
                    Kind = d.Kind,
                    ExternalRef = d.ExternalRef,
                };
                await datasetRepo.AddAsync(fresh, ct);
                result.Add(fresh);
                changed = true;
            }
        }

        if (changed)
            await uow.SaveChangesAsync();

        return result;
    }

    private async Task<(Guid JobId, int Processed, bool Success)> SyncDatasetAsync(
        Connection connection,
        IDataConnector connector,
        DataDataset dataset,
        string triggeredBy,
        CancellationToken ct)
    {
        var jobRepo = uow.Repository<SyncJob>();
        var recordRepo = uow.Repository<RawIngestRecord>();
        var cursorRepo = uow.Repository<SyncCursor>();
        var datasetRepo = uow.Repository<DataDataset>();

        var job = new SyncJob
        {
            Id = Guid.NewGuid(),
            SubTenantId = connection.SubTenantId,
            ConnectionId = connection.Id,
            DatasetId = dataset.Id,
            JobType = "incremental_sync",
            TargetEntity = dataset.Code,
            Status = StatusRunning,
            StartedAt = DateTimeOffset.UtcNow,
            TriggeredBy = triggeredBy,
            IdempotencyKey = $"{connection.Id:N}:{dataset.Code}:{Guid.NewGuid():N}",
        };
        await jobRepo.AddAsync(job, ct);
        await uow.SaveChangesAsync();

        try
        {
            var cursor = await cursorRepo
                .GetQueryable(x => x.ConnectionId == connection.Id && x.TargetEntity == dataset.Code)
                .FirstOrDefaultAsync(ct);
            job.SyncCursorBefore = cursor?.CursorValue;

            var discovered = new DiscoveredDataset(dataset.Code, dataset.Name, dataset.Kind, dataset.ExternalRef);
            var fetched = await connector.FetchAsync(connection, discovered, cursor?.CursorValue, MaxRowsPerDataset, ct);

            var existingRecords = await recordRepo
                .GetQueryable(x => x.DatasetId == dataset.Id)
                .ToListAsync(ct);
            var byExternalId = existingRecords
                .GroupBy(x => x.ExternalId)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

            var created = 0;
            var updated = 0;
            var toAdd = new List<RawIngestRecord>();
            var toUpdate = new List<RawIngestRecord>();
            var receivedAt = DateTimeOffset.UtcNow;

            foreach (var fetchedRecord in fetched.Records)
            {
                if (byExternalId.TryGetValue(fetchedRecord.ExternalId, out var current))
                {
                    current.Payload = fetchedRecord.Payload;
                    current.ReceivedAt = receivedAt;
                    current.ErrorMessage = null;
                    toUpdate.Add(current);
                    updated++;
                }
                else
                {
                    toAdd.Add(new RawIngestRecord
                    {
                        Id = Guid.NewGuid(),
                        DatasetId = dataset.Id,
                        ConnectionId = connection.Id,
                        ExternalId = fetchedRecord.ExternalId,
                        Payload = fetchedRecord.Payload,
                        ReceivedAt = receivedAt,
                    });
                    created++;
                }
            }

            if (toAdd.Count > 0)
                await recordRepo.AddRangeAsync(toAdd, ct);
            if (toUpdate.Count > 0)
                await recordRepo.UpdateRangeAsync(toUpdate, ct);

            if (cursor is null)
            {
                await cursorRepo.AddAsync(new SyncCursor
                {
                    Id = Guid.NewGuid(),
                    ConnectionId = connection.Id,
                    TargetEntity = dataset.Code,
                    CursorValue = fetched.NextCursor,
                    LastSyncAt = receivedAt,
                    LastSyncStatus = StatusSuccess,
                }, ct);
            }
            else
            {
                cursor.CursorValue = fetched.NextCursor;
                cursor.LastSyncAt = receivedAt;
                cursor.LastSyncStatus = StatusSuccess;
                await cursorRepo.UpdateAsync(cursor, ct);
            }

            dataset.RowCount = existingRecords.Count + created;
            dataset.LastSyncedAt = receivedAt;
            dataset.LastSyncStatus = StatusSuccess;
            await datasetRepo.UpdateAsync(dataset, ct);

            job.Status = StatusCompleted;
            job.CompletedAt = DateTimeOffset.UtcNow;
            job.RecordsProcessed = fetched.Records.Count;
            job.RecordsCreated = created;
            job.RecordsUpdated = updated;
            job.SyncCursorAfter = fetched.NextCursor;
            await jobRepo.UpdateAsync(job, ct);
            await uow.SaveChangesAsync();

            return (job.Id, fetched.Records.Count, true);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Đồng bộ dataset {Dataset} của connection {ConnectionId} thất bại.",
                dataset.Code, connection.Id);

            job.Status = StatusFailed;
            job.CompletedAt = DateTimeOffset.UtcNow;
            job.ErrorsCount = 1;
            job.ErrorMessage = ex.Message;
            await jobRepo.UpdateAsync(job, ct);

            dataset.LastSyncStatus = StatusFailed;
            await datasetRepo.UpdateAsync(dataset, ct);

            await uow.SaveChangesAsync();
            return (job.Id, 0, false);
        }
    }
}
