using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Features.Mcp;
using AppCore.Domain.Constants;

namespace AppCore.Application.Tests.Mcp;

public sealed class McpDashboardRulesTests
{
    private static McpDashboardItemSpec Chart(string type, string? width = null)
        => new() { Type = type, Width = width, ModelId = Guid.NewGuid(), Query = new QuerySpec() };

    private static McpDashboardItemSpec Insight(string text = "ok") => new() { Type = "insight", Text = text };

    [Fact]
    public void Valid_spec_has_no_issues()
        => Assert.Empty(McpDashboardRules.ValidateSpec("Doanh thu", [Chart("kpi"), Chart("line"), Insight()]));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Title_is_required(string? title)
        => Assert.Contains(McpDashboardRules.ValidateSpec(title, [Insight()]), i => i.Contains("title"));

    [Fact]
    public void Empty_and_oversized_item_lists_are_rejected()
    {
        Assert.Contains(McpDashboardRules.ValidateSpec("t", []), i => i.Contains("ít nhất một khối"));
        var tooMany = Enumerable.Range(0, McpDashboardRules.MaxItems + 1).Select(_ => Insight()).ToList();
        Assert.Contains(McpDashboardRules.ValidateSpec("t", tooMany), i => i.Contains("Tối đa"));
    }

    [Fact]
    public void Unknown_type_is_rejected_and_names_the_item()
    {
        var issues = McpDashboardRules.ValidateSpec("t", [new() { Type = "gauge2", Title = "X" }]);

        Assert.Contains(issues, i => i.Contains("items[0]") && i.Contains("'X'") && i.Contains("không hợp lệ"));
    }

    [Fact]
    public void Chart_items_need_model_and_query()
    {
        var issues = McpDashboardRules.ValidateSpec("t", [new() { Type = "bar" }]);

        Assert.Contains(issues, i => i.Contains("modelId"));
        Assert.Contains(issues, i => i.Contains("query"));
    }

    [Fact]
    public void Insight_needs_text_within_limit()
    {
        Assert.Contains(McpDashboardRules.ValidateSpec("t", [new() { Type = "insight" }]), i => i.Contains("text"));
        var huge = Insight(new string('x', McpDashboardRules.MaxInsightLength + 1));
        Assert.Contains(McpDashboardRules.ValidateSpec("t", [huge]), i => i.Contains("tối đa"));
    }

    [Fact]
    public void Type_is_case_insensitive_and_unknown_width_is_rejected()
    {
        Assert.Empty(McpDashboardRules.ValidateSpec("t", [Chart("KPI", "Half")]));
        Assert.Contains(McpDashboardRules.ValidateSpec("t", [Chart("kpi", "huge")]), i => i.Contains("width"));
    }

    private static DashboardDraftItem AsItem(string type, GridRect rect)
        => type == McpDashboardRules.Insight
            ? new() { Id = Guid.NewGuid(), Type = DashboardItemTypes.Element, ElementType = "rich_text", Layout = new ItemLayout { Lg = rect } }
            : new() { Id = Guid.NewGuid(), Type = DashboardItemTypes.Widget, Layout = new ItemLayout { Lg = rect } };

    [Fact]
    public void Layout_fits_grid_never_overlaps_and_respects_minimum_sizes()
    {
        (string Type, string? Width)[] plan =
        [
            ("kpi", null), ("kpi", null), ("kpi", null), ("kpi", null), ("kpi", null),
            ("line", null), ("bar", null), ("pie", null), ("table", null), ("insight", null),
            ("line", "quarter"), ("table", "third"), ("kpi", "full"),
        ];

        var rects = McpDashboardRules.Layout(plan);

        Assert.Equal(plan.Length, rects.Count);
        for (var i = 0; i < rects.Count; i++)
        {
            var r = rects[i];
            Assert.InRange(r.X, 0, DashboardLayoutRules.Columns - 1);
            Assert.True(r.X + r.W <= DashboardLayoutRules.Columns, $"item {i} tràn lưới: x={r.X} w={r.W}");

            var type = plan[i].Type;
            var min = DashboardLayoutRules.MinSize(AsItem(type, r), type == McpDashboardRules.Insight ? null : type);
            Assert.True(r.W >= min.W && r.H >= min.H, $"item {i} ({type}) nhỏ hơn tối thiểu {min}: {r.W}x{r.H}");

            for (var j = 0; j < i; j++)
            {
                var o = rects[j];
                var overlap = r.X < o.X + o.W && o.X < r.X + r.W && r.Y < o.Y + o.H && o.Y < r.Y + r.H;
                Assert.False(overlap, $"item {i} đè lên item {j}");
            }
        }
    }

    [Fact]
    public void Layout_wraps_to_a_new_row_below_the_tallest_item_of_the_previous_row()
    {
        var rects = McpDashboardRules.Layout([("kpi", null), ("kpi", null), ("kpi", null), ("kpi", null),
            ("line", null), ("bar", null), ("table", null)]);

        Assert.All(rects.Take(4), r => Assert.Equal(0, r.Y));
        Assert.Equal([0, 6, 12, 18], rects.Take(4).Select(r => r.X));
        Assert.Equal(4, rects[4].Y);
        Assert.Equal(4, rects[5].Y);
        Assert.Equal(12, rects[5].X);
        Assert.Equal(12, rects[6].Y);
        Assert.Equal(0, rects[6].X);
    }

    [Fact]
    public void Requested_width_below_the_minimum_is_raised()
    {
        var rect = McpDashboardRules.Layout([("table", "quarter")]).Single();

        Assert.Equal(8, rect.W);
    }

    [Fact]
    public void Insight_text_is_html_encoded_and_split_into_paragraphs()
    {
        var html = McpDashboardRules.ToSafeHtml("A <b>b</b> & \"c\"\r\n\r\n  Dòng hai  \n");

        Assert.Equal("<p>A &lt;b&gt;b&lt;/b&gt; &amp; &quot;c&quot;</p><p>Dòng hai</p>", html);
        Assert.DoesNotContain("<b>", html);
    }

    [Theory]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<iframe src=//evil></iframe>")]
    public void Insight_never_emits_executable_markup(string payload)
    {
        var html = McpDashboardRules.ToSafeHtml(payload);

        Assert.Equal(2, html.Count(c => c == '<'));
        Assert.StartsWith("<p>", html);
        Assert.EndsWith("</p>", html);
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<iframe", html);
    }

    [Fact]
    public void Personal_app_code_is_stable_unique_and_valid()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        Assert.Equal(McpDashboardRules.PersonalAppCode(a), McpDashboardRules.PersonalAppCode(a));
        Assert.NotEqual(McpDashboardRules.PersonalAppCode(a), McpDashboardRules.PersonalAppCode(b));
        Assert.Matches("^[a-z][a-z0-9_-]{0,99}$", McpDashboardRules.PersonalAppCode(a));
    }
}
