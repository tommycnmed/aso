using AppCore.Application.Features.DashboardStudio;
using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DashboardStudio.Viewer;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Wrappers;
using System.Text;
using System.Text.Json;

namespace AppCore.Application.Tests.DashboardStudio;

public class ViewerSecurityTests
{
    private static readonly Guid CustomersId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static ModelCompileInput Input() => new()
    {
        Definition = new DataModelDefinition
        {
            Sources = [new() { Alias = "c", DatasetId = CustomersId }],
            Output =
            [
                new() { Key = "c.phone", Role = "dimension" },
                new() { Key = "c.channel", Role = "dimension" },
                new() { Key = "c.amount", Role = "measure" },
            ],
        },
        DatasetFields = new Dictionary<Guid, IReadOnlyList<DatasetFieldInfo>>
        {
            [CustomersId] =
            [
                new() { Key = "phone", JsonPath = "phone", Label = "Số điện thoại", DataType = "text", IsPii = true },
                new() { Key = "channel", JsonPath = "channel", Label = "Kênh", DataType = "text" },
                new() { Key = "amount", JsonPath = "amount", Label = "Tiền", DataType = "money" },
            ],
        },
    };

    private static QueryExecutionContext Ctx(bool hidePii) => new() { TenantId = "t", Today = new DateOnly(2026, 10, 20), HidePii = hidePii };

    private static ErrorCode CompileError(QuerySpec spec)
        => Assert.Throws<QueryCompileException>(() => ModelQueryCompiler.Compile(Input(), spec, Ctx(hidePii: true))).Code;

    [Fact]
    public void Pii_dimension_is_masked_only_when_viewer_lacks_permission()
    {
        var spec = new QuerySpec { Dimensions = [new() { Field = "c.phone" }, new() { Field = "c.channel" }], Measures = [new() { Field = "c.amount" }] };
        Assert.Equal(["c.phone"], ModelQueryCompiler.Compile(Input(), spec, Ctx(hidePii: true)).MaskedKeys);
        Assert.Empty(ModelQueryCompiler.Compile(Input(), spec, Ctx(hidePii: false)).MaskedKeys);

        Assert.Equal(ModelQueryCompiler.Compile(Input(), spec, Ctx(false)).Main.Sql, ModelQueryCompiler.Compile(Input(), spec, Ctx(true)).Main.Sql);
    }

    [Fact]
    public void Pii_cannot_be_filtered_or_aggregated_back_to_raw_values()
    {
        Assert.Equal(ErrorCode.NoPermission, CompileError(new QuerySpec
        {
            Measures = [new() { Field = "c.amount" }],
            Filters = [new() { Field = "c.phone", Op = "eq", Value = JsonSerializer.SerializeToElement("0901") }],
        }));
        Assert.Equal(ErrorCode.NoPermission, CompileError(new QuerySpec { Measures = [new() { Field = "c.phone", Agg = "max" }] }));

        var count = ModelQueryCompiler.Compile(Input(), new QuerySpec { Measures = [new() { Field = "c.phone", Agg = "count_distinct" }] }, Ctx(true));
        Assert.Empty(count.MaskedKeys);
    }

    [Fact]
    public void Mask_replaces_values_of_masked_columns_and_comparison_rows()
    {
        var result = new TabularResult
        {
            Columns = [new() { Key = "c.phone", Label = "SĐT", Type = "text", Role = "dimension" }, new() { Key = "n", Label = "N", Type = "integer", Role = "measure" }],
            Rows = [["0901", 3], [null, 1]],
            Comparison = new TabularComparison { Rows = [["0902", 2]] },
        };
        var masked = ModelQueryService.Mask(result, ["c.phone"]);
        Assert.Equal(ModelQueryService.MaskedValue, masked.Rows[0][0]);
        Assert.Null(masked.Rows[1][0]);
        Assert.Equal(3, masked.Rows[0][1]);
        Assert.Equal(ModelQueryService.MaskedValue, masked.Comparison!.Rows[0][0]);
        Assert.Equal("0901", result.Rows[0][0]);
    }

    private static DashboardDraftItem Item(string name, ItemVisibility? visibility = null, Guid? parent = null) => new()
    {
        Id = GuidOf(name), Type = "element", ElementType = "label", ParentId = parent, Visibility = visibility,
    };

    private static Guid GuidOf(string name) => new(Encoding.UTF8.GetBytes(name.PadRight(16, '_'))[..16]);

    private static ViewerScope Viewer(bool admin = false, string[]? departments = null, string[]? roles = null)
        => new(Guid.NewGuid(), admin, null, departments ?? [], roles ?? ["TenantUser"]);

    [Fact]
    public void Viewer_only_receives_items_allowed_for_department_role_and_schedule()
    {
        var now = new DateTimeOffset(2026, 10, 20, 8, 0, 0, TimeSpan.Zero);
        var section = Item("section", new ItemVisibility { Departments = ["FINANCE_ACCOUNTING"] });
        var draft = new DashboardDraft
        {
            Items =
            [
                Item("all"),
                Item("hidden", new ItemVisibility { Hidden = true }),
                Item("marketing", new ItemVisibility { Departments = ["MARKETING"] }),
                Item("admins", new ItemVisibility { Roles = ["tenant_admin"] }),
                Item("expired", new ItemVisibility { To = now.AddDays(-1) }),
                Item("mobile", new ItemVisibility { HideOn = ["lg"] }),
                section,
                Item("child", parent: section.Id),
            ],
            Filters = [new() { Key = "k", Label = "K", Type = "text", Mappings = [new() { ItemId = GuidOf("child"), Field = "x" }, new() { ItemId = GuidOf("all"), Field = "x" }] }],
        };

        IEnumerable<string> Names(DashboardDraft d) => d.Items.Select(i => Encoding.UTF8.GetString(i.Id.ToByteArray()).TrimEnd('_'));

        var marketing = ViewerVisibility.FilterForViewer(draft, Viewer(departments: ["MARKETING"]), now);
        Assert.Equal(["all", "marketing", "mobile"], Names(marketing));
        Assert.Equal([GuidOf("all")], marketing.Filters[0].Mappings.Select(m => m.ItemId));

        Assert.Equal(["all", "mobile", "section", "child"], Names(ViewerVisibility.FilterForViewer(draft, Viewer(departments: ["FINANCE_ACCOUNTING"]), now)));
        Assert.Equal(["all", "marketing", "admins", "mobile", "section", "child"],
            Names(ViewerVisibility.FilterForViewer(draft, Viewer(admin: true, roles: ["TenantAdmin"]), now)));
    }

    [Fact]
    public void Csv_export_has_bom_quotes_and_blocks_formula_injection()
    {
        var result = new TabularResult
        {
            Columns = [new() { Key = "a", Label = "Tên, shop", Type = "text", Role = "dimension" }, new() { Key = "b", Label = "Tiền", Type = "money", Role = "measure" }],
            Rows = [["=HYPERLINK(\"x\")", 1234.5m], ["Shop \"A\"", -5], [JsonSerializer.SerializeToElement(new { name = "Nguyễn A" }), null]],
        };
        var bytes = TabularExport.ToCsv(result);
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("\"Tên, shop\",Tiền", lines[0]);
        Assert.Equal("\"'=HYPERLINK(\"\"x\"\")\",1234.5", lines[1]);
        Assert.Equal("\"Shop \"\"A\"\"\",-5", lines[2]);
        Assert.Equal("Nguyễn A,", lines[3]);

        Assert.StartsWith("tong-quan-Doanh_thu_th", TabularExport.FileName("tong-quan", "Doanh thu (tháng)", "xlsx", DateTimeOffset.UtcNow));
        Assert.True(TabularExport.ToXlsx(result, "Doanh thu / tháng").Length > 1000);
    }
}
