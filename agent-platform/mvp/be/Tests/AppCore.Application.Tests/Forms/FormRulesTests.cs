using AppCore.Application.Features.Forms;
using Json.Schema;
using System.Text.Json;

namespace AppCore.Application.Tests.Forms;

public class FormRulesTests
{
    private static FormDefinition Definition() => new()
    {
        Fields =
        [
            new() { Key = "loai", Type = "select", Label = "Loại", Required = true, Options = [new("ban", "Bán"), new("tra", "Trả hàng")] },
            new() { Key = "ly_do", Type = "textarea", Label = "Lý do trả", Required = true, MaxLength = 20,
                ShowIf = new FormShowIf { Field = "loai", Op = "eq", Value = JsonSerializer.SerializeToElement("tra") } },
            new() { Key = "so_luong", Type = "integer", Label = "Số lượng", Required = true, Min = 1, Max = 100 },
            new() { Key = "tien", Type = "money", Label = "Tiền" },
            new() { Key = "email", Type = "email", Label = "Email" },
            new() { Key = "ngay", Type = "date", Label = "Ngày" },
            new() { Key = "kenh", Type = "multi_select", Label = "Kênh", Options = [new("tiktok", "TikTok"), new("shopee", "Shopee")] },
            new() { Key = "phong", Type = "department", Label = "Phòng ban" },
            new() { Key = "tieu_de", Type = "section", Label = "Chi tiết" },
            new()
            {
                Key = "dong", Type = "repeater", Label = "Sản phẩm", MaxRows = 3,
                Columns = [new() { Key = "sku", Type = "text", Label = "SKU", Required = true }, new() { Key = "sl", Type = "integer", Label = "SL", Min = 1 }],
            },
        ],
    };

    private static (Dictionary<string, JsonElement> Values, List<AppCore.Application.Wrappers.Error> Errors) Submit(object values)
    {
        var definition = Definition();
        var schema = JsonSchema.FromText(FormRules.BuildJsonSchema(definition).ToJsonString());
        var input = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(values))!;
        return FormRules.ValidateSubmission(definition, schema, input);
    }

    private static Dictionary<string, string> ErrorsByField(object values)
        => Submit(values).Errors.ToDictionary(e => e.FieldName ?? "", e => e.Description!);

    [Fact]
    public void Valid_submission_passes_and_drops_fields_hidden_by_show_if()
    {
        var (values, errors) = Submit(new
        {
            loai = "ban", ly_do = "không cần", so_luong = 3, tien = 150000.5, email = "a@b.vn", ngay = "2026-10-21",
            kenh = new[] { "tiktok" }, phong = "MARKETING", dong = new[] { new { sku = "A1", sl = 2 } },
        });
        Assert.Empty(errors);
        Assert.False(values.ContainsKey("ly_do"));
        Assert.Equal(3, values["so_luong"].GetInt32());
    }

    [Fact]
    public void Errors_are_reported_per_field_in_vietnamese()
    {
        var errors = ErrorsByField(new
        {
            loai = "tra", so_luong = "ba", email = "khong-phai-email", ngay = "21/10/2026", kenh = new[] { "lazada" }, phong = "KHONG_CO",
            dong = new object[] { new { sl = 0 } },
        });
        Assert.Equal("Lý do trả là bắt buộc.", errors["ly_do"]);
        Assert.Equal("Số lượng: sai kiểu dữ liệu.", errors["so_luong"]);
        Assert.Equal("Email: email không hợp lệ.", errors["email"]);
        Assert.Equal("Ngày: ngày theo dạng YYYY-MM-DD.", errors["ngay"]);
        Assert.Contains("không nằm trong danh sách", errors["kenh.0"]);
        Assert.Contains("không nằm trong danh sách", errors["phong"]);
        Assert.Equal("Sản phẩm — dòng 1, SKU là bắt buộc.", errors["dong.0.sku"]);
        Assert.Equal("Sản phẩm — dòng 1, SL tối thiểu 1.", errors["dong.0.sl"]);
    }

    [Fact]
    public void Missing_required_unknown_fields_and_limits()
    {
        var errors = ErrorsByField(new { so_luong = 500, la = 1, dong = new[] { new { sku = "1" }, new { sku = "2" }, new { sku = "3" }, new { sku = "4" } } });
        Assert.Equal("Loại là bắt buộc.", errors["loai"]);
        Assert.Equal("Số lượng tối đa 100.", errors["so_luong"]);
        Assert.Equal("Trường 'la' không có trong form.", errors["la"]);
        Assert.Equal("Sản phẩm tối đa 3 dòng.", errors["dong"]);

        Assert.Equal("Số lượng là bắt buộc.", ErrorsByField(new { loai = "ban", so_luong = (int?)null })["so_luong"]);
        Assert.False(ErrorsByField(new { loai = "ban", so_luong = 1, tien = "" }).ContainsKey("tien"));
    }

    [Fact]
    public void Definition_rules_catch_bad_keys_options_and_show_if_order()
    {
        var issues = FormRules.Validate(new FormDefinition
        {
            Fields =
            [
                new() { Key = "Ten", Type = "text", Label = "Tên" },
                new() { Key = "a", Type = "text", Label = "A", ShowIf = new FormShowIf { Field = "b", Op = "eq" } },
                new() { Key = "b", Type = "select", Label = "B" },
                new() { Key = "b", Type = "text", Label = "B2" },
                new() { Key = "meta_x", Type = "text", Label = "X" },
                new() { Key = "r", Type = "repeater", Label = "R", Columns = [new() { Key = "inner", Type = "repeater", Label = "In", Columns = [] }] },
                new() { Key = "z", Type = "khong_co", Label = "Z" },
            ],
        });
        Assert.Contains(issues, i => i.Contains("Mã trường 'Ten'"));
        Assert.Contains(issues, i => i.Contains("trường đứng trước"));
        Assert.Contains(issues, i => i.Contains("'B': cần danh sách lựa chọn"));
        Assert.Contains(issues, i => i.Contains("'b' bị trùng"));
        Assert.Contains(issues, i => i.Contains("'meta_'"));
        Assert.Contains(issues, i => i.Contains("Không lồng bảng lặp"));
        Assert.Contains(issues, i => i.Contains("'khong_co' không hợp lệ"));
        Assert.Empty(FormRules.Validate(Definition()));
    }

    [Fact]
    public void Published_field_cannot_change_storage_type()
    {
        var before = Definition();
        var after = before with { Fields = before.Fields.Select(f => f.Key == "so_luong" ? f with { Type = "text" } : f.Key == "tien" ? f with { Label = "Thành tiền" } : f).ToList() };
        var issues = FormRules.CheckCompatibility(before, after);
        Assert.Single(issues);
        Assert.Contains("so_luong", issues[0]);
    }

    [Theory]
    [InlineData("eq", "\"tra\"", "\"tra\"", true)]
    [InlineData("neq", "\"tra\"", "\"ban\"", true)]
    [InlineData("in", "[\"a\",\"b\"]", "\"b\"", true)]
    [InlineData("eq", "\"tiktok\"", "[\"shopee\",\"tiktok\"]", true)]
    [InlineData("not_empty", "null", "[]", false)]
    [InlineData("empty", "null", "\"\"", true)]
    [InlineData("eq", "5", "5.0", true)]
    public void Show_if_operators(string op, string target, string value, bool expected)
    {
        var cond = new FormShowIf { Field = "x", Op = op, Value = JsonDocument.Parse(target).RootElement };
        Assert.Equal(expected, FormRules.Matches(cond, JsonDocument.Parse(value).RootElement));
    }

    [Fact]
    public void Json_schema_marks_conditional_required_with_if_then()
    {
        var schema = FormRules.BuildJsonSchema(Definition());
        Assert.Equal(["loai", "so_luong"], schema["required"]!.AsArray().Select(n => n!.GetValue<string>()));
        Assert.Equal("ly_do", schema["allOf"]![0]!["then"]!["required"]![0]!.GetValue<string>());
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.Null(schema["properties"]!["tieu_de"]);
    }
}
