using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;

namespace AppCore.Application.Tests.DashboardStudio;

public sealed class PivotTableTests
{
    private static TabularColumn Col(string key, string role, string type = "text") => new()
    {
        Key = key,
        Label = key,
        Role = role,
        Type = type,
    };

    private static TabularResult Sample() => new()
    {
        Columns =
        [
            Col("kenh", FieldRoles.Dimension),
            Col("thang", FieldRoles.Dimension),
            Col("doanh_thu", FieldRoles.Measure, DataTypes.Money),
            Col("so_don", FieldRoles.Measure, DataTypes.Integer),
        ],
        Rows =
        [
            ["TikTok", "T1", 10m, 1],
            ["TikTok", "T2", 20m, 2],
            ["Shopee", "T1", 5m, 1],
        ],
    };

    [Fact]
    public void Pivot_tao_cot_theo_tung_gia_tri_breakdown_va_tung_chi_so()
    {
        var pivot = PivotTable.Transform(Sample(), rowDimensionCount: 1);

        Assert.Equal(5, pivot.Columns.Count);
        Assert.Equal("kenh", pivot.Columns[0].Key);
        Assert.Equal(["T1 · doanh_thu", "T1 · so_don", "T2 · doanh_thu", "T2 · so_don"], pivot.Columns.Skip(1).Select(c => c.Label));
        Assert.All(pivot.Columns.Skip(1), c => Assert.Equal(FieldRoles.Measure, c.Role));

        var tiktok = pivot.Rows.Single(r => (string?)r[0] == "TikTok");
        Assert.Equal([10m, 1, 20m, 2], tiktok.Skip(1).ToArray());

        var shopee = pivot.Rows.Single(r => (string?)r[0] == "Shopee");
        Assert.Equal([5m, 1, null, null], shopee.Skip(1).ToArray());
    }

    [Fact]
    public void Pivot_gioi_han_100_cot_va_danh_dau_truncated()
    {
        var columns = new List<TabularColumn> { Col("kenh", FieldRoles.Dimension), Col("thang", FieldRoles.Dimension), Col("m1", FieldRoles.Measure, DataTypes.Money), Col("m2", FieldRoles.Measure, DataTypes.Integer) };
        var rows = Enumerable.Range(1, 60).Select(i => new object?[] { "A", $"T{i}", (decimal)i, i }).ToList();
        var result = new TabularResult { Columns = columns, Rows = rows };

        var pivot = PivotTable.Transform(result, rowDimensionCount: 1);

        Assert.True(pivot.Columns.Count <= PivotTable.MaxColumns);
        Assert.Equal(1 + ((PivotTable.MaxColumns - 1) / 2) * 2, pivot.Columns.Count);
        Assert.True(pivot.Meta.Truncated);
    }

    [Fact]
    public void Khong_co_breakdown_thi_giu_nguyen()
    {
        var result = Sample() with { Columns = [Sample().Columns[0], Sample().Columns[2]] };
        Assert.Same(result, PivotTable.Transform(result, rowDimensionCount: 1));
    }
}
