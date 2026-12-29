using AppCore.Application.Features.DataStudio.Expressions;

namespace AppCore.Application.Tests.DataStudio;

public class ExpressionCompilerTests
{
    private sealed class TestResolver : IFieldResolver
    {
        private static readonly Dictionary<string, ExprType> Fields = new()
        {
            ["amount"] = ExprType.Number,
            ["discount"] = ExprType.Number,
            ["o.amount"] = ExprType.Number,
            ["status"] = ExprType.Text,
            ["name"] = ExprType.Text,
            ["is_paid"] = ExprType.Boolean,
            ["order_day"] = ExprType.Date,
            ["created_at"] = ExprType.DateTime,
            ["meta"] = ExprType.Json,
        };

        public ResolvedField? Resolve(string name)
            => Fields.TryGetValue(name, out var type) ? new ResolvedField($"f_{name.Replace('.', '_')}", type) : null;
    }

    private static (CompiledExpression Result, SqlParameterBag Bag) Row(string expr)
    {
        var bag = new SqlParameterBag();
        return (ExpressionCompiler.Compile(expr, new TestResolver(), bag, ExpressionContext.Row), bag);
    }

    private static (CompiledExpression Result, SqlParameterBag Bag) Agg(string expr)
    {
        var bag = new SqlParameterBag();
        return (ExpressionCompiler.Compile(expr, new TestResolver(), bag, ExpressionContext.Aggregate), bag);
    }

    private static ExpressionException RowError(string expr)
        => Assert.Throws<ExpressionException>(() => Row(expr));

    private static ExpressionException AggError(string expr)
        => Assert.Throws<ExpressionException>(() => Agg(expr));

    [Fact]
    public void Multiplication_binds_tighter_than_addition()
    {
        var (r, bag) = Row("amount + discount * 2");
        Assert.Equal("(f_amount + (f_discount * @p0))", r.Sql);
        Assert.Equal(ExprType.Number, r.Type);
        Assert.Equal(2m, bag.Items[0].Value);
    }

    [Fact]
    public void Parentheses_override_precedence()
    {
        var (r, _) = Row("(amount + discount) * 2");
        Assert.Equal("((f_amount + f_discount) * @p0)", r.Sql);
    }

    [Fact]
    public void Subtraction_is_left_associative()
    {
        var (r, _) = Row("amount - discount - 1");
        Assert.Equal("((f_amount - f_discount) - @p0)", r.Sql);
    }

    [Fact]
    public void Division_guards_against_zero_and_integer_division()
    {
        var (r, _) = Row("amount / discount");
        Assert.Equal("((f_amount)::numeric / NULLIF(f_discount, 0))", r.Sql);
    }

    [Fact]
    public void And_binds_tighter_than_or_and_not_applies_to_comparison()
    {
        var (r, _) = Row("NOT amount > 1 OR is_paid AND status = 'PAID'");
        Assert.Equal("((NOT (f_amount > @p0)) OR (f_is_paid AND (f_status = @p1)))", r.Sql);
        Assert.Equal(ExprType.Boolean, r.Type);
    }

    [Fact]
    public void Unary_minus()
    {
        var (r, _) = Row("-amount * 2");
        Assert.Equal("((-f_amount) * @p0)", r.Sql);
    }

    [Fact]
    public void Keywords_and_functions_are_case_insensitive()
    {
        var (r, _) = Row("if(is_paid and true, amount, 0)");
        Assert.Equal("(CASE WHEN (f_is_paid AND TRUE) THEN f_amount ELSE @p0 END)", r.Sql);
    }

    [Fact]
    public void Dotted_field_names_are_supported()
    {
        var (r, _) = Row("o.amount * 1.5");
        Assert.Equal("(f_o_amount * @p0)", r.Sql);
    }

    [Fact]
    public void String_literals_are_parameters_with_escaped_quotes()
    {
        var (r, bag) = Row("status = 'Khách''s'");
        Assert.Equal("(f_status = @p0)", r.Sql);
        Assert.Equal("Khách's", bag.Items[0].Value);
        Assert.DoesNotContain("Khách", r.Sql);
    }

    [Fact]
    public void Not_equal_operators_compile_to_sql_inequality()
    {
        Assert.Equal("(f_status <> @p0)", Row("status != 'X'").Result.Sql);
        Assert.Equal("(f_status <> @p0)", Row("status <> 'X'").Result.Sql);
    }

    [Fact]
    public void Is_null_and_is_not_null()
    {
        Assert.Equal("(f_name IS NULL)", Row("name IS NULL").Result.Sql);
        Assert.Equal("(f_name IS NOT NULL)", Row("name is not null").Result.Sql);
    }

    [Fact]
    public void In_and_not_in_lists()
    {
        Assert.Equal("(f_status IN (@p0, @p1))", Row("status IN ('A', 'B')").Result.Sql);
        Assert.Equal("(f_status NOT IN (@p0))", Row("status NOT IN ('A')").Result.Sql);
    }

    [Fact]
    public void Case_expression()
    {
        var (r, _) = Row("CASE WHEN amount > 100 THEN 'lớn' WHEN amount > 10 THEN 'vừa' ELSE 'nhỏ' END");
        Assert.Equal("CASE WHEN (f_amount > @p0) THEN @p1 WHEN (f_amount > @p2) THEN @p3 ELSE @p4 END", r.Sql);
        Assert.Equal(ExprType.Text, r.Type);
    }

    [Fact]
    public void Coalesce_unifies_types()
    {
        var (r, _) = Row("COALESCE(discount, 0)");
        Assert.Equal("COALESCE(f_discount, @p0)", r.Sql);
        Assert.Equal(ExprType.Number, r.Type);
    }

    [Fact]
    public void Date_trunc_on_date_keeps_date_type()
    {
        var (r, _) = Row("DATE_TRUNC('month', order_day)");
        Assert.Equal("DATE_TRUNC('month', f_order_day)::date", r.Sql);
        Assert.Equal(ExprType.Date, r.Type);
    }

    [Fact]
    public void Date_trunc_on_datetime_uses_time_zone()
    {
        var (r, _) = Row("DATE_TRUNC('week', created_at)");
        Assert.Equal("DATE_TRUNC('week', f_created_at, 'Asia/Ho_Chi_Minh')", r.Sql);
        Assert.Equal(ExprType.DateTime, r.Type);
    }

    [Fact]
    public void Date_function_converts_datetime_in_time_zone()
    {
        var (r, _) = Row("DATE(created_at)");
        Assert.Equal("(f_created_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date", r.Sql);
        Assert.Equal(ExprType.Date, r.Type);
    }

    [Fact]
    public void Date_diff_in_days()
    {
        var (r, _) = Row("DATE_DIFF('day', order_day, TODAY())");
        Assert.Equal("(((now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date) - (f_order_day))", r.Sql);
        Assert.Equal(ExprType.Number, r.Type);
    }

    [Fact]
    public void Contains_is_case_insensitive()
    {
        var (r, _) = Row("CONTAINS(name, 'serum')");
        Assert.Equal("(STRPOS(LOWER(f_name), LOWER(@p0)) > 0)", r.Sql);
        Assert.Equal(ExprType.Boolean, r.Type);
    }

    [Fact]
    public void Year_extracts_from_datetime()
    {
        var (r, _) = Row("YEAR(created_at)");
        Assert.Equal("EXTRACT(YEAR FROM (f_created_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date)::int", r.Sql);
    }

    [Fact]
    public void Comparing_date_with_text_literal_uses_date_parameter()
    {
        var (r, bag) = Row("order_day >= '2026-01-01'");
        Assert.Equal(ExprType.Boolean, r.Type);
        Assert.Contains(bag.Items, p => p.Value is DateOnly d && d == new DateOnly(2026, 1, 1));
    }

    [Fact]
    public void Ratio_casts_to_numeric_and_guards_zero()
    {
        var (r, _) = Agg("RATIO(SUM(amount), COUNT_DISTINCT(name))");
        Assert.Equal("((SUM(f_amount))::numeric / NULLIF(COUNT(DISTINCT f_name), 0))", r.Sql);
        Assert.True(r.IsAggregate);
    }

    [Fact]
    public void Sum_if_and_count_if()
    {
        Assert.Equal("SUM(CASE WHEN f_is_paid THEN f_amount END)", Agg("SUM_IF(is_paid, amount)").Result.Sql);
        Assert.Equal("COUNT(CASE WHEN (f_status = @p0) THEN 1 END)", Agg("COUNT_IF(status = 'X')").Result.Sql);
    }

    [Fact]
    public void Count_without_arguments_counts_rows()
    {
        Assert.Equal("COUNT(*)", Agg("COUNT()").Result.Sql);
    }

    [Fact]
    public void Metric_can_combine_aggregates_with_constants()
    {
        var (r, _) = Agg("SUM(amount) - SUM(discount) * 0.1");
        Assert.Equal("(SUM(f_amount) - (SUM(f_discount) * @p0))", r.Sql);
    }

    [Fact]
    public void Unknown_field_reports_position()
    {
        var ex = RowError("amount + amout");
        Assert.Contains("'amout' không tồn tại", ex.Message);
        Assert.Equal(1, ex.Line);
        Assert.Equal(10, ex.Column);
    }

    [Fact]
    public void Adding_text_to_number_is_a_type_error()
    {
        var ex = RowError("name + amount");
        Assert.Contains("Văn bản", ex.Message);
    }

    [Fact]
    public void Comparing_text_with_number_is_a_type_error()
    {
        Assert.Contains("Không thể so sánh", RowError("status = 1").Message);
    }

    [Fact]
    public void Comparing_with_null_requires_is_null()
    {
        Assert.Contains("IS NULL", RowError("name = NULL").Message);
    }

    [Fact]
    public void Unknown_function_is_rejected()
    {
        Assert.Contains("không được hỗ trợ", RowError("PG_SLEEP(10)").Message);
    }

    [Fact]
    public void Aggregate_is_not_allowed_in_row_context()
    {
        Assert.Contains("Không dùng hàm tổng hợp", RowError("SUM(amount)").Message);
    }

    [Fact]
    public void Nested_aggregates_are_rejected()
    {
        Assert.Contains("Không lồng hàm tổng hợp", AggError("SUM(COUNT(amount))").Message);
    }

    [Fact]
    public void Bare_field_in_metric_is_rejected()
    {
        Assert.Contains("phải nằm trong hàm tổng hợp", AggError("SUM(amount) + discount").Message);
    }

    [Fact]
    public void Wrong_argument_count_is_rejected()
    {
        Assert.Contains("cần 3 tham số", RowError("IF(is_paid, 1)").Message);
    }

    [Fact]
    public void Invalid_date_unit_is_rejected()
    {
        Assert.Contains("không hợp lệ", RowError("DATE_TRUNC('decade', order_day)").Message);
    }

    [Fact]
    public void If_branches_must_have_same_type()
    {
        Assert.Contains("kiểu khác nhau", RowError("IF(is_paid, amount, 'x')").Message);
    }

    [Fact]
    public void Sql_injection_attempt_is_a_syntax_error()
    {
        RowError("amount; DROP TABLE users");
        RowError("amount -- comment");
    }

    [Fact]
    public void Unterminated_string_is_rejected()
    {
        Assert.Contains("chưa đóng", RowError("status = 'abc").Message);
    }

    [Fact]
    public void Trailing_tokens_are_rejected()
    {
        Assert.Contains("Không mong đợi", RowError("amount discount").Message);
    }

    [Fact]
    public void Missing_closing_parenthesis_is_rejected()
    {
        Assert.Contains("Thiếu ')'", RowError("ROUND(amount, 2").Message);
    }

    [Fact]
    public void Empty_expression_is_rejected()
    {
        Assert.Contains("trống", RowError("   ").Message);
    }

    [Fact]
    public void Json_field_cannot_be_compared()
    {
        Assert.Throws<ExpressionException>(() => Row("meta = meta"));
    }

    [Fact]
    public void Multi_line_error_position()
    {
        var ex = RowError("amount +\n  nope");
        Assert.Equal(2, ex.Line);
        Assert.Equal(3, ex.Column);
        Assert.StartsWith("Dòng 2, cột 3:", ex.DisplayMessage);
    }
}
