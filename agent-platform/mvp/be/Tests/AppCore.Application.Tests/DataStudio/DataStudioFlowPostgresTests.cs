using AppCore.Application.Features.DataStudio.Fields;
using AppCore.Application.Features.DataStudio.Metrics;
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

public sealed class DataStudioFlowPostgresTests : IAsyncLifetime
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
        public int Count => _items.Count;
    }

    private readonly string _tenant = "it-" + Guid.NewGuid().ToString("N")[..12];
    private readonly Guid _datasetId = Guid.NewGuid();
    private FakeTenant _tenantContext = null!;
    private FakeUser _user = null!;
    private FakeCache _cache = null!;
    private ApplicationDbContext _db = null!;
    private ApplicationUnitOfWork _uow = null!;
    private ModelQueryService _queryService = null!;
    private ModelQueryExecutor _executor = null!;

    private static long EpochMs(int y, int m, int d) => new DateTimeOffset(y, m, d, 9, 0, 0, TimeSpan.FromHours(7)).ToUnixTimeMilliseconds();

    public async Task InitializeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;

        _tenantContext = new FakeTenant(_tenant);
        _user = new FakeUser();
        _cache = new FakeCache();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(PostgresFactAttribute.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        _db = new ApplicationDbContext(options, _user, _tenantContext);
        _uow = new ApplicationUnitOfWork(_db, _tenantContext);
        _executor = new ModelQueryExecutor(_db);
        _queryService = new ModelQueryService(_uow, _executor, _cache, _tenantContext, NullLogger<ModelQueryService>.Instance);

        await _uow.Repository<DataDataset>().AddAsync(new DataDataset
        {
            Id = _datasetId,
            ConnectionId = Guid.Empty,
            Code = "kpi_booking",
            Name = "KPI booking",
            Kind = "lark_table",
        });
        await _uow.SaveChangesAsync();

        var payloads = new object[]
        {
            new Dictionary<string, object?> { ["Mã KPI"] = "K1", ["Doanh số"] = "1.200.000", ["Ngày thiết lập"] = EpochMs(2026, 10, 1), ["Nhân sự"] = new[] { new { id = "ou_1", name = "Vy Thế" } }, ["Kênh"] = new[] { "TikTok" }, ["Nhân sự xác nhận"] = true },
            new Dictionary<string, object?> { ["Mã KPI"] = "K2", ["Doanh số"] = "350.000", ["Ngày thiết lập"] = EpochMs(2026, 10, 5), ["Nhân sự"] = new[] { new { id = "ou_2", name = "Phương Anh" } }, ["Kênh"] = new[] { "Shopee" }, ["Nhân sự xác nhận"] = false },
            new Dictionary<string, object?> { ["Mã KPI"] = "K3", ["Doanh số"] = "15.000.000", ["Ngày thiết lập"] = EpochMs(2026, 9, 20), ["Nhân sự"] = new[] { new { id = "ou_1", name = "Vy Thế" } }, ["Kênh"] = new[] { "TikTok", "Shopee" }, ["Nhân sự xác nhận"] = true },
            new Dictionary<string, object?> { ["Mã KPI"] = "K4", ["Doanh số"] = "chưa chốt", ["Ngày thiết lập"] = EpochMs(2026, 10, 7), ["Nhân sự"] = new[] { new { id = "ou_2", name = "Phương Anh" } }, ["Kênh"] = new[] { "TikTok" }, ["Nhân sự xác nhận"] = false },
        };
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        var i = 0;
        foreach (var payload in payloads)
        {
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO raw_ingest_records (id, dataset_id, connection_id, external_id, payload, received_at, processed, created, is_deleted, tenant_id)
                VALUES (gen_random_uuid(), @d, @c, @e, @p::jsonb, now(), false, now(), false, @t)
                """, connection);
            cmd.Parameters.AddWithValue("d", _datasetId);
            cmd.Parameters.AddWithValue("c", Guid.Empty);
            cmd.Parameters.AddWithValue("e", $"r{i++}");
            cmd.Parameters.AddWithValue("p", JsonSerializer.Serialize(payload));
            cmd.Parameters.AddWithValue("t", _tenant);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    public async Task DisposeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        foreach (var table in new[] { "raw_ingest_records", "data_datasets", "dh_dataset_fields", "dh_data_models", "dh_data_model_versions",
                     "dh_data_model_fields", "dh_metrics", "dh_dependencies" })
        {
            await using var cmd = new NpgsqlCommand($"DELETE FROM {table} WHERE tenant_id = @t", connection);
            cmd.Parameters.AddWithValue("t", _tenant);
            await cmd.ExecuteNonQueryAsync();
        }
        await _db.DisposeAsync();
    }

    private static T Ok<T>(BaseResult<T> result)
    {
        Assert.True(result.Success, string.Join("; ", result.Errors?.Select(e => e.Description) ?? []));
        return result.Data;
    }

    [PostgresFact]
    public async Task Full_data_preparation_flow()
    {
        var inferred = Ok(await new InferDatasetFieldsHandler(_uow).Handle(new InferDatasetFieldsQuery(_datasetId), default))
            .ToDictionary(x => x.Field.Key, x => x.Field);
        Assert.Equal("text", inferred["doanh_so"].DataType);
        Assert.Equal("datetime", inferred["ngay_thiet_lap"].DataType);
        Assert.Equal("epoch_ms", inferred["ngay_thiet_lap"].DateFormat);
        Assert.Equal("person", inferred["nhan_su"].DisplayType);
        Assert.Equal("multi_option", inferred["kenh"].DisplayType);
        Assert.Equal("boolean", inferred["nhan_su_xac_nhan"].DataType);

        var fields = inferred.Values.Select(f => new DatasetFieldDto
        {
            Key = f.Key,
            JsonPath = f.JsonPath,
            Label = f.Label,
            DataType = f.Key == "doanh_so" ? "money" : f.DataType,
            DisplayType = f.Key == "doanh_so" ? "currency" : f.DisplayType,
            Locale = f.Key == "doanh_so" ? "vi" : f.Locale,
            DateFormat = f.DateFormat,
        }).ToList();
        var saved = Ok(await new SaveDatasetFieldsHandler(_uow).Handle(new SaveDatasetFieldsCommand { DatasetId = _datasetId, Fields = fields }, default));
        Assert.Equal(fields.Count, saved.Count);

        var bad = await new SaveDatasetFieldsHandler(_uow).Handle(new SaveDatasetFieldsCommand
        {
            DatasetId = _datasetId,
            Fields = [new() { Key = "Bad Key", JsonPath = "$..x", Label = "", DataType = "nope" }],
        }, default);
        Assert.False(bad.Success);
        Assert.True(bad.Errors.Count >= 4);

        var validation = Ok(await new ValidateDatasetFieldsHandler(_uow, _executor, _tenantContext)
            .Handle(new ValidateDatasetFieldsCommand { DatasetId = _datasetId }, default)).ToDictionary(v => v.Key);
        Assert.Equal(75m, validation["doanh_so"].ValidRatio);
        Assert.Equal(["chưa chốt"], validation["doanh_so"].InvalidSamples);
        Assert.Equal(100m, validation["ngay_thiet_lap"].ValidRatio);
        Assert.Equal(75m, (await _db.DatasetFields.AsNoTracking().FirstAsync(f => f.DatasetId == _datasetId && f.Key == "doanh_so")).ValidRatio);

        var model = Ok(await new CreateDataModelHandler(_uow, _tenantContext).Handle(new CreateDataModelCommand { Code = "kpi_booking", Name = "KPI booking" }, default));
        Assert.Equal("draft", model.Status);
        var duplicate = await new CreateDataModelHandler(_uow, _tenantContext).Handle(new CreateDataModelCommand { Code = "kpi_booking", Name = "Trùng" }, default);
        Assert.False(duplicate.Success);

        var definition = new DataModelDefinition
        {
            Sources = [new() { Alias = "k", DatasetId = _datasetId }],
            Steps =
            [
                new() { Type = "calc", Key = "ngay", Expr = "DATE(k.ngay_thiet_lap)", DataType = "date" },
                new() { Type = "calc", Key = "thuong", Expr = "IF(k.nhan_su_xac_nhan, k.doanh_so * 0.01, 0)", DataType = "money" },
            ],
            Output =
            [
                new() { Key = "ngay", Role = "time", Label = "Ngày" },
                new() { Key = "k.nhan_su", Role = "dimension" },
                new() { Key = "k.kenh", Role = "dimension" },
                new() { Key = "k.ma_kpi", Role = "id" },
                new() { Key = "k.doanh_so", Role = "measure" },
                new() { Key = "thuong", Role = "measure", Label = "Thưởng" },
            ],
        };
        var draft = Ok(await new UpdateDataModelDraftHandler(_uow, _tenantContext)
            .Handle(new UpdateDataModelDraftCommand { Id = model.Id, Definition = definition }, default));
        Assert.Empty(draft.Issues);
        Assert.True(draft.HasUnpublishedChanges);

        var broken = Ok(await new UpdateDataModelDraftHandler(_uow, _tenantContext).Handle(new UpdateDataModelDraftCommand
        {
            Id = model.Id,
            Definition = definition with { Steps = [.. definition.Steps, new() { Type = "calc", Key = "x", Expr = "k.doanh_so + k.kenh" }] },
        }, default));
        Assert.Single(broken.Issues);
        Ok(await new UpdateDataModelDraftHandler(_uow, _tenantContext).Handle(new UpdateDataModelDraftCommand { Id = model.Id, Definition = definition }, default));

        var preview = Ok(await new PreviewDataModelHandler(_uow, _queryService, _executor, _tenantContext)
            .Handle(new PreviewDataModelQuery(model.Id), default));
        Assert.Equal(4, preview.TotalRows);
        Assert.Equal(4, preview.Data.Rows.Count);
        var amountStat = preview.ColumnStats.Single(s => s.Key == "k.doanh_so");
        Assert.Equal(25m, amountStat.NullRatio);
        Assert.Equal(15_000_000m, amountStat.Max);
        Assert.Contains(preview.Warnings, w => w.Contains("doanh_so") && w.Contains("75"));

        var notPublished = await _queryService.ExecuteAsync(new ModelQueryRequest { ModelId = model.Id, Spec = new() { Measures = [new() { Field = "k.doanh_so" }] } });
        Assert.Equal(ErrorCode.ModelNotPublished, notPublished.Errors.Single().ErrorCode);

        var published = Ok(await new PublishDataModelHandler(_uow, _tenantContext, _user, _queryService)
            .Handle(new PublishDataModelCommand { Id = model.Id, ChangeNote = "Bản đầu" }, default));
        Assert.Equal(1, published.PublishedVersion);
        Assert.Equal("published", published.Status);
        Assert.False(published.HasUnpublishedChanges);
        Assert.Equal(6, published.PublishedFields.Count);
        Assert.Equal("person", published.PublishedFields.Single(f => f.Key == "k.nhan_su").DisplayType);

        var byPerson = Ok(await new AdminQueryHandler(_queryService).Handle(new AdminQueryCommand
        {
            ModelId = model.Id,
            Spec = new()
            {
                Dimensions = [new() { Field = "k.nhan_su" }],
                Measures = [new() { Field = "k.doanh_so" }, new() { Field = "thuong" }],
                Filters = [new() { Field = "ngay", Op = "between", Value = JsonSerializer.SerializeToElement(new[] { "2026-10-01", "2026-10-31" }) }],
            },
        }, default));
        var people = byPerson.Rows.ToDictionary(r => (string)r[0]!, r => ((decimal?)r[1], (decimal?)r[2]));
        Assert.Equal((1_200_000m, 12_000m), people["Vy Thế"]);
        Assert.Equal((350_000m, 0m), people["Phương Anh"]);
        Assert.False(byPerson.Meta.Cached);
        var again = Ok(await new AdminQueryHandler(_queryService).Handle(new AdminQueryCommand
        {
            ModelId = model.Id,
            Spec = new()
            {
                Dimensions = [new() { Field = "k.nhan_su" }],
                Measures = [new() { Field = "k.doanh_so" }, new() { Field = "thuong" }],
                Filters = [new() { Field = "ngay", Op = "between", Value = JsonSerializer.SerializeToElement(new[] { "2026-10-01", "2026-10-31" }) }],
            },
        }, default));
        Assert.True(again.Meta.Cached);

        var aov = Ok(await new SaveMetricHandler(_uow, _tenantContext).Handle(new SaveMetricCommand
        {
            ModelId = model.Id,
            Code = "ty_le_xac_nhan",
            Label = "Tỷ lệ xác nhận",
            Expression = "RATIO(COUNT_IF(thuong > 0), COUNT(k.ma_kpi))",
            Format = "percent",
        }, default));
        var rate = Ok(await _queryService.ExecuteAsync(new ModelQueryRequest { ModelId = model.Id, Spec = new() { Measures = [new() { Metric = aov.Code }] } }));
        Assert.Equal(0.5m, Math.Round((decimal)rate.Rows.Single()[0]!, 4));

        var badMetric = await new SaveMetricHandler(_uow, _tenantContext).Handle(new SaveMetricCommand
        {
            ModelId = model.Id, Code = "bad", Label = "Bad", Expression = "SUM(k.kenh)",
        }, default);
        Assert.False(badMetric.Success);

        var rowCheck = Ok(await new ValidateExpressionHandler(_uow, _tenantContext).Handle(new ValidateExpressionQuery
        {
            ModelId = model.Id, Expression = "k.doanh_so * 2", Context = "row",
        }, default));
        Assert.True(rowCheck.Valid);
        Assert.Equal("decimal", rowCheck.DataType);
        var rowError = Ok(await new ValidateExpressionHandler(_uow, _tenantContext).Handle(new ValidateExpressionQuery
        {
            ModelId = model.Id, Expression = "k.doanh_so + ", Context = "row",
        }, default));
        Assert.False(rowError.Valid);
        Assert.Equal(1, rowError.Line);
        var aggError = Ok(await new ValidateExpressionHandler(_uow, _tenantContext).Handle(new ValidateExpressionQuery
        {
            ModelId = model.Id, Expression = "SUM(k.doanh_so) + thuong", Context = "aggregate",
        }, default));
        Assert.False(aggError.Valid);
        Assert.DoesNotContain("probe", aggError.Error);

        var values = Ok(await new GetFieldValuesHandler(_queryService).Handle(new GetFieldValuesQuery { ModelId = model.Id, Field = "k.nhan_su" }, default));
        Assert.Equal(2, values.Count);
        Assert.All(values, v => Assert.Equal(2, v.Count));
        var searched = Ok(await new GetFieldValuesHandler(_queryService).Handle(new GetFieldValuesQuery { ModelId = model.Id, Field = "k.nhan_su", Search = "vy" }, default));
        Assert.Equal("Vy Thế", searched.Single().Value);

        await _uow.Repository<DataDependency>().AddAsync(new DataDependency
        {
            Id = Guid.NewGuid(), SourceType = "widget", SourceId = Guid.NewGuid(),
            TargetType = "model", TargetId = model.Id, Fields = ["thuong", "k.doanh_so"],
        });
        await _uow.SaveChangesAsync();

        var withoutBonus = definition with { Output = definition.Output.Where(o => o.Key != "thuong").ToList() };
        Ok(await new UpdateDataModelDraftHandler(_uow, _tenantContext).Handle(new UpdateDataModelDraftCommand { Id = model.Id, Definition = withoutBonus }, default));
        var impact = Ok(await new GetDataModelImpactHandler(_uow, _tenantContext).Handle(new GetDataModelImpactQuery(model.Id), default));
        Assert.False(impact.CanPublish);
        Assert.Contains(impact.Changes, c => c.Key == "thuong" && c.Kind == "removed");
        Assert.Equal(["thuong"], impact.Dependents.Single().Fields);

        var blocked = await new PublishDataModelHandler(_uow, _tenantContext, _user, _queryService).Handle(new PublishDataModelCommand { Id = model.Id }, default);
        Assert.False(blocked.Success);
        var deleteBlocked = await new DeleteDataModelHandler(_uow, _user).Handle(new DeleteDataModelCommand(model.Id), default);
        Assert.False(deleteBlocked.Success);

        var withExtra = definition with { Output = [.. definition.Output, new() { Key = "k.nhan_su_xac_nhan", Role = "dimension" }] };
        Ok(await new UpdateDataModelDraftHandler(_uow, _tenantContext).Handle(new UpdateDataModelDraftCommand { Id = model.Id, Definition = withExtra }, default));
        var v2 = Ok(await new PublishDataModelHandler(_uow, _tenantContext, _user, _queryService).Handle(new PublishDataModelCommand { Id = model.Id }, default));
        Assert.Equal(2, v2.PublishedVersion);
        Assert.Equal(0, _cache.Count);

        var list = await new GetDataModelsHandler(_uow).Handle(new GetDataModelsQuery(), default);
        Assert.Equal(1, list.Data!.Single(m => m.Id == model.Id).DependentCount);
    }
}
