using AppCore.Application.Features.Skills;

namespace AppCore.Application.Tests.Skills;

public sealed class SkillRendererTests
{
    private static readonly SkillParameter[] Params =
    [
        new("company_name", "Tên công ty", "text", "Công ty mặc định", false),
        new("tone", "Giọng văn", "text", null, true),
        new("target", "Mục tiêu", "number", "100", false),
    ];

    private static SkillLayer Layer(string label, object values, string? extra = null)
        => new(label, ((IEnumerable<KeyValuePair<string, string>>)values.GetType().GetProperties()
            .Select(p => new KeyValuePair<string, string>(p.Name, p.GetValue(values)?.ToString() ?? ""))).ToDictionary(k => k.Key, k => k.Value), extra);

    private const string Md = "---\nname: x\ndescription: d\n---\nChào {{company_name}}, giọng {{ tone }}, mục tiêu {{target}}.";

    private static RenderedSkill Render(params SkillLayer[] layers)
        => SkillRenderer.Render(Md, new Dictionary<string, string> { ["references/a.md"] = "{{company_name}}" }, Params, layers);

    [Fact]
    public void Defaults_apply_and_required_without_value_is_reported()
    {
        var r = Render();

        Assert.Contains("Chào Công ty mặc định", r.SkillMd);
        Assert.Contains("{{ tone }}", r.SkillMd);
        Assert.Equal(["tone"], r.MissingParameters);
    }

    [Fact]
    public void Later_layers_override_earlier_ones_per_key()
    {
        var r = Render(
            Layer("công ty", new { company_name = "CN MED", tone = "trang trọng" }),
            Layer("công ty con", new { company_name = "CN MED Bắc" }),
            Layer("phòng Marketing", new { tone = "năng động" }));

        Assert.Contains("Chào CN MED Bắc, giọng năng động", r.SkillMd);
        Assert.Empty(r.MissingParameters);
        Assert.Equal("CN MED Bắc", r.ParameterValues["company_name"]);
    }

    [Fact]
    public void Unknown_keys_in_an_overlay_are_ignored()
    {
        var r = Render(Layer("công ty", new { tone = "x", hack = "y" }));

        Assert.False(r.ParameterValues.ContainsKey("hack"));
    }

    [Fact]
    public void Values_are_not_substituted_recursively()
    {
        var r = Render(Layer("công ty", new { tone = "{{company_name}}" }));

        Assert.Contains("giọng {{company_name}},", r.SkillMd);
    }

    [Fact]
    public void Extra_instructions_are_appended_in_layer_order_with_substitution()
    {
        var r = Render(
            Layer("công ty", new { tone = "a" }, "Luôn xưng hô với {{company_name}}."),
            Layer("phòng Marketing", new { tone = "b" }, "Thêm số liệu theo kênh."));

        var first = r.SkillMd.IndexOf("Hướng dẫn bổ sung — công ty", StringComparison.Ordinal);
        var second = r.SkillMd.IndexOf("Hướng dẫn bổ sung — phòng Marketing", StringComparison.Ordinal);
        Assert.True(first > 0 && second > first);
        Assert.Contains("xưng hô với Công ty mặc định", r.SkillMd);
        Assert.StartsWith("---\nname: x", r.SkillMd);
    }

    [Fact]
    public void Blank_extra_instructions_add_nothing()
        => Assert.DoesNotContain("Hướng dẫn bổ sung", Render(Layer("công ty", new { tone = "a" }, "   ")).SkillMd);

    [Fact]
    public void Reference_files_are_rendered_but_parameters_json_is_left_untouched()
    {
        var files = new Dictionary<string, string> { ["references/a.md"] = "{{company_name}}", ["parameters.json"] = "[{\"default\":\"{{company_name}}\"}]" };

        var r = SkillRenderer.Render(Md, files, Params, []);

        Assert.Equal("Công ty mặc định", r.Files["references/a.md"]);
        Assert.Equal(files["parameters.json"], r.Files["parameters.json"]);
    }

    [Fact]
    public void Overlong_values_are_truncated()
    {
        var r = Render(Layer("công ty", new { tone = new string('x', 5000) }));

        Assert.Equal(SkillRenderer.MaxParameterValueLength, r.ParameterValues["tone"].Length);
    }

    [Theory]
    [InlineData("text", "bất kỳ", true)]
    [InlineData("number", "12.5", true)]
    [InlineData("number", "mười", false)]
    [InlineData("boolean", "true", true)]
    [InlineData("boolean", "yes", false)]
    public void Value_validation_follows_declared_type(string type, string value, bool valid)
        => Assert.Equal(valid, SkillRenderer.ValidateValue(new SkillParameter("k", "k", type, null, false), value) is null);

    [Fact]
    public void Control_characters_and_overlong_values_fail_validation()
    {
        var p = new SkillParameter("k", "k", "text", null, false);

        Assert.NotNull(SkillRenderer.ValidateValue(p, "a\u0007b"));
        Assert.NotNull(SkillRenderer.ValidateValue(p, new string('x', SkillRenderer.MaxParameterValueLength + 1)));
        Assert.Null(SkillRenderer.ValidateValue(p, "dòng 1\ndòng 2"));
    }
}
