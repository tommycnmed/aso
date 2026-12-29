using AppCore.Application.Features.DashboardStudio.Assets;
using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DataStudio.Query;
using System.Text;
using System.Text.Json;

namespace AppCore.Application.Tests.DashboardStudio;

public sealed class DashboardRulesTests
{
    private static readonly Guid KpiWidget = Guid.NewGuid();
    private static readonly Guid TableWidget = Guid.NewGuid();
    private static readonly Dictionary<Guid, string> Widgets = new() { [KpiWidget] = "kpi", [TableWidget] = "table" };

    private static JsonElement Json(object o) => JsonSerializer.SerializeToElement(o);

    private static DashboardDraftItem Widget(Guid widgetId, int x = 0, int y = 0, int w = 8, int h = 6, Guid? parent = null, string? tab = null) => new()
    {
        Id = Guid.NewGuid(), Type = "widget", WidgetId = widgetId, ParentId = parent, TabKey = tab,
        Layout = new ItemLayout { Lg = new GridRect { X = x, Y = y, W = w, H = h } },
    };

    private static DashboardDraftItem Element(string type, int w = 12, int h = 4, object? config = null, Guid? parent = null) => new()
    {
        Id = Guid.NewGuid(), Type = "element", ElementType = type, ParentId = parent,
        Config = config is null ? null : Json(config),
        Layout = new ItemLayout { Lg = new GridRect { W = w, H = h } },
    };

    private static List<string> Validate(params DashboardDraftItem[] items) => DashboardLayoutRules.Validate(new DashboardDraft { Items = [.. items] }, Widgets);

    [Fact]
    public void Valid_layout_passes()
    {
        var tabs = Element("tabs", 24, 10, new { tabs = new[] { new { key = "t1", title = "Doanh số" }, new { key = "t2", title = "Kho" } } });
        Assert.Empty(Validate(
            Element("banner", 24, 4, new { title = "SAL-01" }),
            Widget(KpiWidget, 0, 4, 4, 3),
            Widget(TableWidget, 4, 4, 20, 8),
            tabs,
            Widget(KpiWidget, 0, 0, 6, 3, tabs.Id, "t1")));
    }

    [Theory]
    [InlineData(-1, 0, 8, 6, "không được âm")]
    [InlineData(20, 0, 8, 6, "vượt quá 24 cột")]
    [InlineData(0, 0, 4, 3, "tối thiểu 8 × 6")]
    public void Grid_rules(int x, int y, int w, int h, string expected)
        => Assert.Contains(Validate(Widget(TableWidget, x, y, w, h)), i => i.Contains(expected));

    [Fact]
    public void Minimum_size_by_type()
    {
        Assert.Contains(Validate(Widget(KpiWidget, 0, 0, 3, 3)), i => i.Contains("4 × 3"));
        Assert.Contains(Validate(Element("banner", 8, 4)), i => i.Contains("12 × 4"));
        Assert.Empty(Validate(Element("button", 2, 1)));
    }

    [Fact]
    public void Missing_widget_and_bad_element()
    {
        Assert.Contains(Validate(Widget(Guid.NewGuid())), i => i.Contains("không tồn tại"));
        Assert.Contains(Validate(Element("marquee")), i => i.Contains("không hợp lệ"));
        var dup = Widget(KpiWidget, w: 4, h: 3);
        Assert.Contains(Validate(dup, dup), i => i.Contains("id duy nhất"));
    }

    [Fact]
    public void Section_and_tabs_rules()
    {
        var section = Element("section", 24, 8);
        var tabs = Element("tabs", 24, 8, new { tabs = new[] { new { key = "a" } } });
        Assert.Contains(Validate(section, Element("section", 12, 4, parent: section.Id)), i => i.Contains("không lồng"));
        Assert.Contains(Validate(tabs, Widget(KpiWidget, 0, 0, 4, 3, tabs.Id, "zz")), i => i.Contains("chọn tab"));
        Assert.Contains(Validate(Widget(KpiWidget, 0, 0, 4, 3, Guid.NewGuid())), i => i.Contains("Section hoặc Tabs"));
        Assert.Contains(Validate(Element("tabs", 24, 8, new { tabs = Array.Empty<object>() })), i => i.Contains("1–20 tab"));
    }

    [Fact]
    public void Limits_per_dashboard()
    {
        var tables = Enumerable.Range(0, 11).Select(i => Widget(TableWidget, 0, i * 6)).ToArray();
        Assert.Contains(Validate(tables), i => i.Contains("Tối đa 10 bảng"));
        var iframes = Enumerable.Range(0, 11).Select(_ => Element("iframe", 6, 6)).ToArray();
        Assert.Contains(Validate(iframes), i => i.Contains("Tối đa 10 iframe"));
    }

    [Fact]
    public void Filter_rules()
    {
        var chart = Widget(KpiWidget, w: 4, h: 3);
        var banner = Element("banner", 24, 4);
        DashboardDraftFilter F(string key, string type = "multi_select", params FilterMapping[] maps) => new() { Key = key, Label = key, Type = type, Mappings = [.. maps] };
        List<string> V(params DashboardDraftFilter[] filters) => DashboardLayoutRules.Validate(new DashboardDraft { Items = [chart, banner], Filters = [.. filters] }, Widgets);

        Assert.Empty(V(F("shop", maps: new FilterMapping { ItemId = chart.Id, Field = "o.shop" }), F("ngay", "date_range")));
        Assert.Contains(V(F("Shop!")), i => i.Contains("chữ thường"));
        Assert.Contains(V(F("shop"), F("shop")), i => i.Contains("bị trùng"));
        Assert.Contains(V(F("shop", "slider")), i => i.Contains("loại 'slider'"));
        Assert.Contains(V(F("shop", maps: new FilterMapping { ItemId = banner.Id, Field = "x" })), i => i.Contains("không phải widget"));
        Assert.Contains(V(F("shop", maps: new FilterMapping { ItemId = chart.Id })), i => i.Contains("chọn trường"));
        Assert.Empty(V(F("shop", maps: new FilterMapping { ItemId = chart.Id, Ignore = true })));
        Assert.Contains(V(F("sp") with { DependsOn = ["shop"] }), i => i.Contains("phụ thuộc 'shop'"));
        Assert.Contains(DashboardLayoutRules.Validate(new DashboardDraft
        {
            Items = [new() { Id = Guid.NewGuid(), Type = "filter", FilterKey = "ngay", Layout = new() { Lg = new() { W = 4, H = 2 } } }],
        }, Widgets), i => i.Contains("chưa được khai báo"));
    }

    private static readonly Guid ItemA = Guid.NewGuid();
    private static readonly Guid ItemB = Guid.NewGuid();

    private static readonly List<DashboardDraftFilter> Filters =
    [
        new() { Key = "ngay", Label = "Ngày", Type = "date_range", Default = Json("last_30_days"),
            Mappings = [new() { ItemId = ItemA, Field = "o.ngay" }, new() { ItemId = ItemB, Field = "k.ngay_dat" }] },
        new() { Key = "shop", Label = "Shop", Type = "multi_select",
            Mappings = [new() { ItemId = ItemA, Field = "o.shop" }, new() { ItemId = ItemB, Field = "k.ten_shop" }] },
        new() { Key = "tien", Label = "Tiền", Type = "number_range", Mappings = [new() { ItemId = ItemA, Field = "o.tien" }, new() { ItemId = ItemB, Ignore = true }] },
        new() { Key = "kenh", Label = "Kênh", Type = "select", Required = true, Mappings = [new() { ItemId = ItemB, Field = "k.kenh" }] },
    ];

    [Fact]
    public void Merge_maps_one_filter_to_fields_of_different_models()
    {
        var values = new Dictionary<string, JsonElement> { ["shop"] = Json(new[] { "A", "B" }), ["tien"] = Json(new object?[] { 100, null }), ["kenh"] = Json("TikTok") };
        var a = DashboardFilterMerger.Apply(new QuerySpec { Filters = [new() { Field = "o.trang_thai", Op = "eq" }] }, ItemA, Filters, values);
        Assert.Equal(["ngay", "shop", "tien"], a.AppliedFilters);
        Assert.Equal(["o.trang_thai", "o.ngay", "o.shop", "o.tien"], a.Spec.Filters.Select(f => f.Field));
        Assert.Equal(["eq", "relative", "in", "gte"], a.Spec.Filters.Select(f => f.Op));
        Assert.Equal("last_30_days", a.Spec.Filters[1].Value!.Value.GetString());

        var b = DashboardFilterMerger.Apply(new QuerySpec(), ItemB, Filters, values);
        Assert.Equal(["k.ngay_dat", "k.ten_shop", "k.kenh"], b.Spec.Filters.Select(f => f.Field));
    }

    [Fact]
    public void Merge_required_and_empty_values()
    {
        var empty = new Dictionary<string, JsonElement> { ["shop"] = Json(Array.Empty<string>()), ["ngay"] = Json(new { from = "2026-10-01", to = "2026-10-31" }) };
        var b = DashboardFilterMerger.Apply(new QuerySpec(), ItemB, Filters, empty);
        Assert.Equal(["Kênh"], b.MissingRequired);
        Assert.Single(b.Spec.Filters);
        Assert.Equal("between", b.Spec.Filters[0].Op);
    }

    [Theory]
    [InlineData("select", "\"A\"", "eq")]
    [InlineData("multi_select", "[\"A\"]", "eq")]
    [InlineData("text", "\" son \"", "contains")]
    [InlineData("boolean", "true", "eq")]
    [InlineData("number_range", "{\"max\": 5}", "lte")]
    [InlineData("date_range", "{\"preset\": \"this_month\"}", "relative")]
    [InlineData("date_range", "[\"2026-10-01\", \"2026-10-31\"]", "between")]
    public void Clause_by_filter_type(string type, string json, string op)
        => Assert.Equal(op, DashboardFilterMerger.ToClauses(type, "f", JsonDocument.Parse(json).RootElement).Single().Op);

    [Fact]
    public void Asset_detection_by_magic_bytes()
    {
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 2, 0, 0, 0, 1, 0x2C };
        Assert.Equal((".png", "image/png"), AssetRules.Detect(png));
        Assert.Equal((512, 300), AssetRules.Dimensions(png));
        Assert.Equal(".gif", AssetRules.Detect("GIF89a\x10\0\x08\0"u8.ToArray())?.Extension);
        Assert.Equal((16, 8), AssetRules.Dimensions("GIF89a\x10\0\x08\0"u8.ToArray()));
        Assert.Null(AssetRules.Detect("MZ\x90\0 executable"u8.ToArray()));
        Assert.Null(AssetRules.Detect("<html><script>alert(1)</script></html>"u8.ToArray()));
    }

    [Theory]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'><circle r='4'/></svg>", null)]
    [InlineData("<svg><script>alert(1)</script></svg>", "script")]
    [InlineData("<svg onload='alert(1)'></svg>", "on*")]
    [InlineData("<svg><a href='javascript:alert(1)'>x</a></svg>", "javascript")]
    [InlineData("<svg><foreignObject><div/></foreignObject></svg>", "foreignObject")]
    [InlineData("<svg><image href='https://evil/x.png'/></svg>", "ngoài")]
    [InlineData("<?xml version='1.0'?><!DOCTYPE svg [<!ENTITY x 'y'>]><svg/>", "ENTITY")]
    public void Svg_safety(string svg, string? reason)
    {
        var bytes = Encoding.UTF8.GetBytes(svg);
        Assert.Equal(".svg", AssetRules.Detect(bytes)?.Extension);
        var unsafeReason = AssetRules.UnsafeSvg(bytes);
        if (reason is null) Assert.Null(unsafeReason);
        else Assert.Contains(reason, unsafeReason);
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef.png", true)]
    [InlineData("../../etc/passwd", false)]
    [InlineData("0123456789abcdef0123456789abcdef.exe", false)]
    public void Public_file_names(string file, bool ok) => Assert.Equal(ok, AssetRules.PublicFile().IsMatch(file));
}
