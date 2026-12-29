using AppCore.Application.Features.DataStudio.Fields;
using System.Text.Json;

namespace AppCore.Application.Tests.DataStudio;

public class FieldTypeInferenceTests
{
    private static List<IReadOnlyDictionary<string, object?>> Rows(params string[] json)
        => json.Select(j => (IReadOnlyDictionary<string, object?>)JsonSerializer.Deserialize<Dictionary<string, object?>>(j)!).ToList();

    private static InferredField Single(params string[] json) => FieldTypeInference.Infer(Rows(json)).Single();

    private static InferredField Column(string key, IEnumerable<object?> values)
        => FieldTypeInference.Infer(values.Select(v => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
        {
            [key] = v is null ? null : JsonSerializer.SerializeToElement(v),
        }).ToList()).Single();

    [Fact]
    public void Vietnamese_formatted_numbers_are_money_like_numbers_with_vi_locale()
    {
        var f = Single("""{"Tổng tiền":"1.200.000"}""", """{"Tổng tiền":"350.000"}""", """{"Tổng tiền":"12.500.000"}""");
        Assert.Equal("integer", f.DataType);
        Assert.Equal("vi", f.Locale);
        Assert.Equal("tong_tien", f.Key);
        Assert.Equal("$['Tổng tiền']", f.JsonPath);
    }

    [Fact]
    public void English_formatted_decimals()
    {
        var f = Single("""{"price":"1,234.50"}""", """{"price":"99.90"}""", """{"price":"10,000.00"}""");
        Assert.Equal("decimal", f.DataType);
        Assert.Equal("en", f.Locale);
    }

    [Fact]
    public void Currency_symbols_make_money()
    {
        var f = Single("""{"gia":"₫15,000,000"}""", """{"gia":"200.000 đ"}""", """{"gia":"₫12"}""");
        Assert.Equal("money", f.DataType);
        Assert.Equal("currency", f.DisplayType);
    }

    [Fact]
    public void Percent_strings_make_percent()
    {
        var f = Single("""{"ac":"12%"}""", """{"ac":"23.5%"}""", """{"ac":"100%"}""");
        Assert.Equal("percent", f.DataType);
    }

    [Fact]
    public void Json_numbers_are_numbers()
    {
        Assert.Equal("integer", Single("""{"qty":1}""", """{"qty":20}""").DataType);
        Assert.Equal("decimal", Single("""{"rate":1.5}""", """{"rate":2}""").DataType);
    }

    [Fact]
    public void Five_percent_garbage_is_tolerated_and_reported()
    {
        var values = Enumerable.Range(1, 19).Select(i => (object?)(i * 1000)).Append("không rõ").ToList();
        var f = Column("amount", values);
        Assert.Equal("integer", f.DataType);
        Assert.Equal(95m, f.ValidRatio);
    }

    [Fact]
    public void Mostly_text_column_stays_text()
    {
        var f = Single("""{"note":"abc 12"}""", """{"note":"12"}""", """{"note":"xyz"}""");
        Assert.Equal("text", f.DataType);
    }

    [Fact]
    public void Iso_dates_and_datetimes()
    {
        Assert.Equal("date", Single("""{"d":"2026-10-01"}""", """{"d":"2026-10-20"}""").DataType);
        Assert.Equal("datetime", Single("""{"d":"2026-10-01T08:00:00Z"}""", """{"d":"2026-10-20T10:30:00+07:00"}""").DataType);
    }

    [Fact]
    public void Vietnamese_dates()
    {
        Assert.Equal("date", Single("""{"ngay":"24/07/2026"}""", """{"ngay":"1/8/2026"}""").DataType);
        Assert.Equal("datetime", Single("""{"ngay":"24/07/2026 09:33"}""", """{"ngay":"25/08/2026 15:00"}""").DataType);
    }

    [Fact]
    public void Epoch_ms_with_date_hint_in_name_is_datetime()
    {
        var f = Single("""{"Ngày đặt":1785000000000}""", """{"Ngày đặt":1786000000000}""");
        Assert.Equal("datetime", f.DataType);
        Assert.Equal("epoch_ms", f.DateFormat);
    }

    [Fact]
    public void Epoch_like_numbers_without_date_hint_stay_numbers()
    {
        Assert.Equal("integer", Single("""{"revenue":1785000000000}""", """{"revenue":1786000000000}""").DataType);
    }

    [Fact]
    public void Booleans_from_json_and_vietnamese_words()
    {
        Assert.Equal("boolean", Single("""{"ok":true}""", """{"ok":false}""").DataType);
        Assert.Equal("boolean", Single("""{"xac_nhan":"Có"}""", """{"xac_nhan":"không"}""", """{"xac_nhan":"có"}""").DataType);
    }

    [Fact]
    public void Low_cardinality_text_becomes_enum()
    {
        var values = Enumerable.Range(0, 100).Select(i => (object?)(i % 3 == 0 ? "Đang bán" : i % 3 == 1 ? "Ngừng bán" : "Hết hàng")).ToList();
        var f = Column("trang_thai", values);
        Assert.Equal("enum", f.DataType);
        Assert.Equal("option", f.DisplayType);
        Assert.Equal(3, f.EnumValues!.Count);
    }

    [Fact]
    public void High_cardinality_text_stays_text()
    {
        var f = Column("name", Enumerable.Range(0, 40).Select(i => (object?)$"Sản phẩm {i}"));
        Assert.Equal("text", f.DataType);
    }

    [Fact]
    public void Lark_person_field()
    {
        var f = Single("""{"PIC":[{"id":"ou_1","name":"Vy Thế"}]}""", """{"PIC":[{"id":"ou_2","name":"Phương Anh","email":"a@x.vn"}]}""");
        Assert.Equal("text", f.DataType);
        Assert.Equal("person", f.DisplayType);
    }

    [Fact]
    public void Lark_multi_option_and_url_fields()
    {
        Assert.Equal("multi_option", Single("""{"kenh":["TikTok","Shopee"]}""", """{"kenh":["TikTok"]}""").DisplayType);
        Assert.Equal("url", Single("""{"link":{"text":"Xem","link":"https://a.vn"}}""", """{"link":{"text":"B","link":"https://b.vn"}}""").DisplayType);
    }

    [Fact]
    public void Nested_objects_are_flattened_two_levels()
    {
        var fields = FieldTypeInference.Infer(Rows("""{"payment":{"total":100,"method":"cod"},"id":"a"}""", """{"payment":{"total":250,"method":"card"},"id":"b"}"""));
        var total = fields.Single(f => f.JsonPath == "$.payment.total");
        Assert.Equal("payment_total", total.Key);
        Assert.Equal("integer", total.DataType);
        Assert.Contains(fields, f => f.JsonPath == "$.payment.method");
    }

    [Fact]
    public void Missing_and_empty_values_are_not_counted_as_invalid()
    {
        var f = FieldTypeInference.Infer(Rows("""{"a":1}""", """{"a":null}""", """{"a":""}""", """{"b":1}""")).First(x => x.Key == "a");
        Assert.Equal("integer", f.DataType);
        Assert.Equal(1, f.NonNullCount);
        Assert.Equal(100m, f.ValidRatio);
    }

    [Fact]
    public void Keys_are_unique_snake_case()
    {
        var fields = FieldTypeInference.Infer(Rows("""{"Mã đơn":"1","ma_don":"2","123":"x"}"""));
        Assert.Equal(["ma_don", "ma_don_2", "f_123"], fields.Select(f => f.Key));
    }

    [Theory]
    [InlineData("Tổng tiền (VNĐ)", "tong_tien_vnd")]
    [InlineData("Đơn hàng", "don_hang")]
    [InlineData("  ", "field")]
    [InlineData("% tăng trưởng", "tang_truong")]
    public void Slug(string input, string expected)
    {
        Assert.Equal(expected, FieldTypeInference.Slug(input));
    }
}
