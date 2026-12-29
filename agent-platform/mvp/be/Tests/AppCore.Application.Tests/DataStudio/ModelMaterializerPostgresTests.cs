using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.DataStudio;
using AppCore.Infrastructure.Persistence.Contexts;
using AppCore.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using System.Collections.Concurrent;
using System.Text.Json;

namespace AppCore.Application.Tests.DataStudio;

public sealed class ModelMaterializerPostgresTests : IAsyncLifetime
{
    private sealed class FakeTenant(string tenantId) : ITenantContext
    {
        public string? TenantId { get; private set; } = tenantId;
        public string? TenantCode => "IT";
        public void SetTenant(string? tenantId, string? tenantCode) => TenantId = tenantId;
        public void Clear() => TenantId = null;
    }

    private sealed class FakeUser : IAuthenticatedUserService
    {
        public string UserId { get; } = Guid.NewGuid().ToString();
        public string UserName => "integration-test";
        public Task<List<string>> GetUserRoles() => Task.FromResult(new List<string> { "tenant_admin" });
    }

    private sealed class FakeCache : ICacheService
    {
        private readonly ConcurrentDictionary<string, object?> _items = new();
        public T? Get<T>(string key) => _items.TryGetValue(key, out var v) ? (T?)v : default;
        public Task<T?> GetAsync<T>(string key) => Task.FromResult(Get<T>(key));
        public void Set<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null) => _items[key] = value;
        public Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null) { Set(key, value); return Task.CompletedTask; }
        public void Remove(string key) => _items.TryRemove(key, out _);
        public Task RemoveAsync(string key) { Remove(key); return Task.CompletedTask; }
        public void RemoveByPrefix(string prefixKey) { foreach (var k in _items.Keys.Where(k => k.StartsWith(prefixKey))) Remove(k); }
        public Task RemoveByPrefixAsync(string prefixKey) { RemoveByPrefix(prefixKey); return Task.CompletedTask; }
        public bool Exists(string key) => _items.ContainsKey(key);
        public Task<bool> ExistsAsync(string key) => Task.FromResult(Exists(key));
        public Task<bool> TryAcquireLockAsync(string key, string value, TimeSpan expiration) => Task.FromResult(true);
        public Task ReleaseLockAsync(string key) => Task.CompletedTask;
    }

    private readonly string _tenant = "it-" + Guid.NewGuid().ToString("N")[..12];
    private readonly Guid _datasetId = Guid.NewGuid();
    private readonly Guid _modelId = Guid.NewGuid();
    private FakeTenant _tenantContext = null!;
    private FakeCache _cache = null!;
    private ApplicationDbContext _db = null!;
    private ApplicationUnitOfWork _uow = null!;
    private ModelQueryService _queryService = null!;

    private string MartTable => $"mart.m_{_modelId.ToString("N")[..12]}_v1";

    public async Task InitializeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;

        _tenantContext = new FakeTenant(_tenant);
        _cache = new FakeCache();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(PostgresFactAttribute.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        _db = new ApplicationDbContext(options, new FakeUser(), _tenantContext);
        _uow = new ApplicationUnitOfWork(_db, _tenantContext);
        var executor = new ModelQueryExecutor(_db);
        _queryService = new ModelQueryService(_uow, executor, _cache, _tenantContext, NullLogger<ModelQueryService>.Instance);

        await _uow.Repository<DataDataset>().AddAsync(new DataDataset
        {
            Id = _datasetId,
            ConnectionId = Guid.Empty,
            Code = "don_hang",
            Name = "Đơn hàng",
            Kind = "lark_table",
        });
        await _uow.Repository<DatasetField>().AddRangeAsync(
        [
            new() { Id = Guid.NewGuid(), DatasetId = _datasetId, Key = "shop", JsonPath = "shop", Label = "Shop", DataType = "text", OnError = "null", SortOrder = 0 },
            new() { Id = Guid.NewGuid(), DatasetId = _datasetId, Key = "amount", JsonPath = "amount", Label = "Doanh thu", DataType = "money", OnError = "null", SortOrder = 1, ParseOptionsJson = """{"locale":"vi"}""" },
        ]);

        var definition = new DataModelDefinition
        {
            Sources = [new() { Alias = "o", DatasetId = _datasetId }],
            Output =
            [
                new() { Key = "o.shop", Role = "dimension", Label = "Shop" },
                new() { Key = "o.amount", Role = "measure", Label = "Doanh thu", DefaultAgg = "sum" },
            ],
            RowSecurity = new() { SubTenantField = "o.shop" },
        };
        await _uow.Repository<DataModel>().AddAsync(new DataModel
        {
            Id = _modelId,
            Code = "don_hang_model",
            Name = "Đơn hàng",
            Status = "published",
            PublishedVersion = 1,
            StorageMode = "materialized",
            DraftDefinitionJson = definition.ToJson(),
        });
        await _uow.Repository<DataModelVersion>().AddAsync(new DataModelVersion
        {
            Id = Guid.NewGuid(),
            ModelId = _modelId,
            Version = 1,
            DefinitionJson = definition.ToJson(),
            PublishedAt = DateTimeOffset.UtcNow,
        });
        await _uow.Repository<DataDependency>().AddAsync(new DataDependency
        {
            Id = Guid.NewGuid(),
            SourceType = "model",
            SourceId = _modelId,
            TargetType = "dataset",
            TargetId = _datasetId,
        });
        await _uow.SaveChangesAsync();

        await InsertRecordsAsync(("Shop A", "1.200.000"), ("Shop B", "800.000"));
    }

    public async Task DisposeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;

        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using (var drop = new NpgsqlCommand($"DROP TABLE IF EXISTS {MartTable}, {MartTable}__new", connection))
            await drop.ExecuteNonQueryAsync();
        foreach (var table in new[] { "raw_ingest_records", "data_datasets", "dh_dataset_fields", "dh_data_models",
                     "dh_data_model_versions", "dh_model_refresh_runs", "dh_dependencies" })
        {
            await using var cmd = new NpgsqlCommand($"DELETE FROM {table} WHERE tenant_id = @t", connection);
            cmd.Parameters.AddWithValue("t", _tenant);
            await cmd.ExecuteNonQueryAsync();
        }
        await _db.DisposeAsync();
    }

    private async Task InsertRecordsAsync(params (string Shop, string Amount)[] records)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        for (var i = 0; i < records.Length; i++)
        {
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, payload, received_at, processed, created, is_deleted, tenant_id)
                VALUES (gen_random_uuid(), @d, @c, @e, @p::jsonb, now(), false, now(), false, @t)
                """, connection);
            cmd.Parameters.AddWithValue("d", _datasetId);
            cmd.Parameters.AddWithValue("c", Guid.Empty);
            cmd.Parameters.AddWithValue("e", $"r{i}-{Guid.NewGuid():N}");
            cmd.Parameters.AddWithValue("p", JsonSerializer.Serialize(new { shop = records[i].Shop, amount = records[i].Amount }));
            cmd.Parameters.AddWithValue("t", _tenant);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static T Ok<T>(BaseResult<T> result)
    {
        Assert.True(result.Success, string.Join("; ", result.Errors?.Select(e => e.Description) ?? []));
        return result.Data;
    }

    [PostgresFact]
    public async Task Refresh_ghi_bang_mart_va_truy_van_doc_bang_vat_ly()
    {
        var materializer = new ModelMaterializer(_db, _uow, _cache, _tenantContext, NullLogger<ModelMaterializer>.Instance);
        var first = Ok(await materializer.RefreshAsync(_modelId, "manual"));
        Assert.Equal(2, first.RowsWritten);
        Assert.Equal(MartTable, first.PhysicalTable);

        var total = Ok(await _queryService.ExecuteAsync(new ModelQueryRequest
        {
            ModelId = _modelId,
            Spec = new() { Measures = [new() { Field = "o.amount" }] },
        }));
        Assert.Equal(2_000_000m, total.Rows.Single()[0]);

        await using (var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString))
        {
            await connection.OpenAsync();
            await using var cmd = new NpgsqlCommand($"SELECT count(*) FROM {MartTable} WHERE tenant_id = @t", connection);
            cmd.Parameters.AddWithValue("t", _tenant);
            Assert.Equal(2L, (long)(await cmd.ExecuteScalarAsync())!);
        }

        await InsertRecordsAsync(("Shop A", "300.000"));
        var second = Ok(await materializer.RefreshAsync(_modelId, "manual"));
        Assert.Equal(3, second.RowsWritten);

        var after = Ok(await _queryService.ExecuteAsync(new ModelQueryRequest
        {
            ModelId = _modelId,
            Spec = new() { Measures = [new() { Field = "o.amount" }] },
        }));
        Assert.Equal(2_300_000m, after.Rows.Single()[0]);

        var runs = await _uow.Repository<ModelRefreshRun>()
            .GetQueryable(x => x.ModelId == _modelId).OrderBy(x => x.StartedAt).ToListAsync();
        Assert.Equal(2, runs.Count);
        Assert.All(runs, r => Assert.Equal("succeeded", r.Status));
        Assert.Equal(3, runs[^1].RowsWritten);
    }
}
