using AppCore.Application.Features.DataStudio.Metrics;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Wrappers;
using System.Text.Json;

namespace AppCore.Application.Tests.DataStudio;

public class FieldValuesTests
{
    [Fact]
    public async Task Count_from_cached_rows_is_read_without_cast_error()
    {
        var rows = RowsFromJson("""[["tiktok",12],["shopee",3]]""");
        var handler = new GetFieldValuesHandler(new FakeQueryService(new TabularResult { Rows = rows }));

        var response = await handler.Handle(new GetFieldValuesQuery { ModelId = Guid.NewGuid(), Field = "kenh" }, default);

        Assert.True(response.Success);
        Assert.Equal([12L, 3L], response.Data!.Select(v => v.Count));
        var first = response.Data![0].Value;
        Assert.Equal("tiktok", first is JsonElement e ? e.GetString() : first?.ToString());
    }

    [Fact]
    public async Task Count_from_plain_rows_still_works()
    {
        var handler = new GetFieldValuesHandler(new FakeQueryService(new TabularResult { Rows = [["tiktok", 12L], ["shopee", 3m]] }));

        var response = await handler.Handle(new GetFieldValuesQuery { ModelId = Guid.NewGuid(), Field = "kenh" }, default);

        Assert.True(response.Success);
        Assert.Equal([12L, 3L], response.Data!.Select(v => v.Count));
    }

    [Fact]
    public void Cache_round_trip_restores_clr_values()
    {
        var original = new TabularResult { Rows = [["tiktok", 12L, 1234.5m, true, null]] };

        var json = JsonSerializer.Serialize(original, ModelQueryService.CacheJson);
        var back = JsonSerializer.Deserialize<TabularResult>(json, ModelQueryService.CacheJson)!;

        Assert.Equal("tiktok", back.Rows[0][0]);
        Assert.Equal(12L, back.Rows[0][1]);
        Assert.Equal(1234.5m, back.Rows[0][2]);
        Assert.Equal(true, back.Rows[0][3]);
        Assert.Null(back.Rows[0][4]);
    }

    private static List<object?[]> RowsFromJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.EnumerateArray()
            .Select(row => row.EnumerateArray().Select(cell => (object?)cell.Clone()).ToArray())
            .ToList();
    }

    private sealed class FakeQueryService(TabularResult result) : IModelQueryService
    {
        public Task<BaseResult<TabularResult>> ExecuteAsync(ModelQueryRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(BaseResult<TabularResult>.Ok(result));

        public Task<BaseResult<List<TabularColumn>>> ValidateAsync(ModelQueryRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(BaseResult<List<TabularColumn>>.Ok([]));

        public Task InvalidateAsync(Guid modelId) => Task.CompletedTask;
    }
}
