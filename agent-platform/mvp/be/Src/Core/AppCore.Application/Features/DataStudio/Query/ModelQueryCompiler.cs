using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AppCore.Application.Features.DataStudio.Query;

public sealed class ModelQueryCompiler
{
    private static readonly HashSet<string> DateGrains = ["day", "week", "month", "quarter", "year"];

    private readonly ModelCompileInput _input;
    private readonly QuerySpec _spec;
    private readonly QueryExecutionContext _ctx;
    private readonly ExpressionCompilerOptions _exprOptions;

    private ModelQueryCompiler(ModelCompileInput input, QuerySpec spec, QueryExecutionContext ctx)
    {
        _input = input;
        _spec = spec;
        _ctx = ctx;
        _exprOptions = new ExpressionCompilerOptions { TimeZone = ctx.TimeZone };
        if (!SqlText.IsValidTimeZone(ctx.TimeZone))
            throw new QueryCompileException(ErrorCode.InvalidQuery, $"Múi giờ '{ctx.TimeZone}' không hợp lệ.");
    }

    public static CompiledQuery Compile(ModelCompileInput input, QuerySpec spec, QueryExecutionContext ctx)
        => new ModelQueryCompiler(input, spec, ctx).CompileCore();

    private sealed record DimensionPlan(BaseColumn Column, string? Grain, string Key, string Alias, ExprType Type, string DataType);

    private sealed record BreakdownPlan(BaseColumn Column, int? Top, string OthersLabel, string Alias);

    private sealed record MeasurePlan(string Key, string Alias, BaseColumn? Column, string? Agg, MetricInfo? Metric,
        string Label, string DataType, string? Format);

    private string _mode = null!;
    private ModelBase _meta = null!;
    private readonly List<DimensionPlan> _dimensions = [];
    private BreakdownPlan? _breakdown;
    private readonly List<MeasurePlan> _measures = [];
    private readonly List<FilterClause> _filters = [];
    private readonly List<string> _orderBy = [];
    private readonly List<string> _maskedKeys = [];
    private int _limit;
    private int _offset;

    private CompiledQuery CompileCore()
    {
        _meta = ModelBaseBuilder.Build(_input, _ctx, new SqlParameterBag());

        _mode = _spec.Mode?.ToLowerInvariant() switch
        {
            QueryModes.Rows => QueryModes.Rows,
            QueryModes.Aggregate => QueryModes.Aggregate,
            null => _spec.Measures.Count == 0 && _spec.Breakdown is null ? QueryModes.Rows : QueryModes.Aggregate,
            _ => throw Invalid($"Chế độ truy vấn '{_spec.Mode}' không hợp lệ (aggregate, rows)."),
        };

        PlanDimensions();
        PlanBreakdown();
        PlanMeasures();
        PlanFilters();

        var resultKeys = ResultColumns().Select(c => c.Key).ToList();
        if (resultKeys.Count == 0)
            throw Invalid("Truy vấn cần ít nhất một cột hoặc chỉ số.");
        if (resultKeys.Distinct(StringComparer.Ordinal).Count() != resultKeys.Count)
            throw Invalid("Key cột kết quả bị trùng — đặt key riêng cho measure.");

        PlanSortAndPaging();

        var main = Render(_filters, countOnly: false);
        var count = Render(_filters, countOnly: true);

        CompiledStatement? comparison = null;
        DateRange? comparisonRange = null;
        if (_spec.Comparison is { } cmp)
            (comparison, comparisonRange) = RenderComparison(cmp);

        return new CompiledQuery
        {
            Mode = _mode,
            Main = main,
            Count = count,
            Comparison = comparison,
            ComparisonRange = comparisonRange,
            Columns = ResultColumns(),
            Limit = _limit,
            MaskedKeys = _maskedKeys,
        };
    }

    private void PlanDimensions()
    {
        foreach (var (dimension, index) in _spec.Dimensions.Select((d, i) => (d, i)))
        {
            var column = Column(dimension.Field, "dimensions");
            var grain = dimension.Grain?.ToLowerInvariant();
            var type = column.Type;
            var dataType = column.DataType;

            if (grain is not null)
            {
                if (_mode == QueryModes.Rows)
                    throw Invalid("Chế độ rows không dùng grain — bỏ grain hoặc chuyển sang aggregate.");
                if (!ExprTypes.IsTemporal(column.Type))
                    throw Invalid($"Grain chỉ dùng cho trường ngày/giờ ('{dimension.Field}').");
                if (!(DateGrains.Contains(grain) || (grain == "hour" && column.Type == ExprType.DateTime)))
                    throw Invalid($"Grain '{dimension.Grain}' không hợp lệ (hour, day, week, month, quarter, year).");
                (type, dataType) = grain == "hour" ? (ExprType.DateTime, DataTypes.DateTime) : (ExprType.Date, DataTypes.Date);
            }
            else if (_mode == QueryModes.Aggregate && column.Type == ExprType.Json)
            {
                throw Invalid($"Không nhóm theo trường JSON '{dimension.Field}'.");
            }

            if (_ctx.HidePii && column.IsPii)
                _maskedKeys.Add(column.Key);
            _dimensions.Add(new DimensionPlan(column, grain, column.Key, $"d{index}", type, dataType));
        }
    }

    private void PlanBreakdown()
    {
        if (_spec.Breakdown is not { } breakdown)
            return;
        if (_mode == QueryModes.Rows)
            throw Invalid("Chế độ rows không dùng breakdown.");
        var column = Column(breakdown.Field, "breakdown");
        if (column.Type == ExprType.Json)
            throw Invalid($"Không chia nhóm theo trường JSON '{breakdown.Field}'.");
        if (breakdown.Top is { } top && (top < 1 || top > _ctx.Limits.MaxBreakdownTop))
            throw Invalid($"Top của breakdown phải từ 1 đến {_ctx.Limits.MaxBreakdownTop}.");
        if (_ctx.HidePii && column.IsPii)
            _maskedKeys.Add(column.Key);
        _breakdown = new BreakdownPlan(column, breakdown.Top, breakdown.OthersLabel ?? "Khác", "b0");
    }

    private void PlanMeasures()
    {
        if (_mode == QueryModes.Rows && _spec.Measures.Count > 0)
            throw Invalid("Chế độ rows không dùng measure.");

        foreach (var (measure, index) in _spec.Measures.Select((m, i) => (m, i)))
        {
            var alias = $"m{index}";
            if (!string.IsNullOrWhiteSpace(measure.Metric))
            {
                var metric = _input.Metrics.FirstOrDefault(m => m.Code == measure.Metric)
                    ?? throw new QueryCompileException(ErrorCode.DataFieldNotFound, $"Chỉ số '{measure.Metric}' không tồn tại.");
                var compiled = CompileMetric(metric, new SqlParameterBag());
                if (compiled.Type != ExprType.Number)
                    throw new QueryCompileException(ErrorCode.InvalidExpression, $"Chỉ số '{metric.Code}' phải trả về kiểu Số.");
                _measures.Add(new MeasurePlan(measure.Key ?? metric.Code, alias, null, null, metric,
                    metric.Label, DataTypes.Decimal, metric.Format));
                continue;
            }

            var column = Column(measure.Field ?? "", "measures");
            var agg = (measure.Agg ?? column.DefaultAgg ?? (column.Type == ExprType.Number ? Aggregations.Sum : Aggregations.Count))
                .ToLowerInvariant();
            if (!Aggregations.All.Contains(agg))
                throw Invalid($"Hàm tổng hợp '{measure.Agg}' không hợp lệ.");
            if (agg is Aggregations.Sum or Aggregations.Avg && column.Type != ExprType.Number)
                throw Invalid($"{agg} cần trường kiểu Số ('{column.Key}').");
            if (agg is Aggregations.Min or Aggregations.Max && column.Type is ExprType.Boolean or ExprType.Json)
                throw Invalid($"{agg} không áp dụng cho trường '{column.Key}'.");
            if (_ctx.HidePii && column.IsPii && agg is not (Aggregations.Count or Aggregations.CountDistinct))
                throw PiiDenied(column);

            var dataType = agg switch
            {
                Aggregations.Count or Aggregations.CountDistinct => DataTypes.Integer,
                Aggregations.Avg => column.DataType == DataTypes.Integer ? DataTypes.Decimal : column.DataType,
                _ => column.DataType,
            };
            _measures.Add(new MeasurePlan(measure.Key ?? column.Key, alias, column, agg, null, column.Label, dataType, column.Format));
        }
    }

    private void PlanFilters()
    {
        foreach (var filter in _spec.Filters)
        {
            var column = Column(filter.Field, "filters");
            if (_ctx.HidePii && column.IsPii)
                throw PiiDenied(column);
            _filters.Add(FilterClause.Create(column.Key, column.Sql, column.Type, filter.Op, filter.Value, _ctx));
        }
    }

    private void PlanSortAndPaging()
    {
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var d in _dimensions)
            aliases.TryAdd(d.Key, d.Alias);
        if (_breakdown is not null)
            aliases.TryAdd(_breakdown.Column.Key, _breakdown.Alias);
        foreach (var m in _measures)
            aliases.TryAdd(m.Key, m.Alias);

        foreach (var sort in _spec.Sort)
        {
            if (!aliases.TryGetValue(sort.Field, out var alias))
                throw Invalid($"Chỉ sắp xếp theo cột có trong kết quả ('{sort.Field}').");
            var dir = sort.Dir?.ToLowerInvariant() switch
            {
                "desc" => "DESC",
                "asc" or null => "ASC",
                _ => throw Invalid($"Chiều sắp xếp '{sort.Dir}' không hợp lệ (asc, desc)."),
            };
            _orderBy.Add($"{SqlText.Identifier(alias)} {dir} NULLS LAST");
        }
        if (_orderBy.Count == 0)
        {
            var count = _mode == QueryModes.Rows ? 1 : _dimensions.Count + (_breakdown is null ? 0 : 1);
            for (var i = 1; i <= count; i++)
                _orderBy.Add($"{i} ASC NULLS LAST");
        }

        var (defaultLimit, maxLimit) = _mode == QueryModes.Rows
            ? (_ctx.Limits.DefaultDetailRows, _ctx.Limits.MaxDetailRows)
            : (_ctx.Limits.DefaultAggregateRows, _ctx.Limits.MaxAggregateRows);
        if (_spec.Limit is < 1)
            throw Invalid("Limit phải lớn hơn 0.");
        if (_spec.Offset is < 0)
            throw Invalid("Offset không được âm.");
        _limit = Math.Min(_spec.Limit ?? defaultLimit, maxLimit);
        _offset = _spec.Offset ?? 0;
    }

    private CompiledStatement Render(IReadOnlyList<FilterClause> filters, bool countOnly)
    {
        var bag = new SqlParameterBag();
        var model = ModelBaseBuilder.Build(_input, _ctx, bag);
        var where = RenderWhere(filters, bag);
        var ctes = new List<string> { $"b AS ({model.Sql})" };

        if (_mode == QueryModes.Rows)
        {
            if (countOnly)
                return Statement($"WITH {string.Join(", ", ctes)} SELECT COUNT(*) FROM b{where}", bag);

            var columns = _dimensions.Select(d => $"{d.Column.Sql} AS {SqlText.Identifier(d.Alias)}");
            return Statement(
                $"WITH {string.Join(", ", ctes)} SELECT {string.Join(", ", columns)} FROM b{where}" +
                $" ORDER BY {string.Join(", ", _orderBy)} LIMIT {_limit} OFFSET {_offset}", bag);
        }

        var select = new List<string>();
        foreach (var d in _dimensions)
            select.Add($"{DimensionSql(d)} AS {SqlText.Identifier(d.Alias)}");

        if (_breakdown is { } breakdown)
        {
            if (breakdown.Top is { } top)
            {
                var rank = _measures.Count > 0 ? MeasureSql(_measures[0], bag) : "COUNT(*)";
                var notNull = $"{breakdown.Column.Sql} IS NOT NULL";
                var topWhere = string.IsNullOrEmpty(where) ? $" WHERE {notNull}" : $"{where} AND {notNull}";
                ctes.Add($"top_b AS (SELECT {breakdown.Column.Sql} AS v FROM b{topWhere} GROUP BY 1 ORDER BY {rank} DESC NULLS LAST LIMIT {top})");
                select.Add($"CASE WHEN {breakdown.Column.Sql} IS NULL THEN NULL WHEN {breakdown.Column.Sql} IN (SELECT v FROM top_b) " +
                           $"THEN ({breakdown.Column.Sql})::text ELSE {bag.Add(breakdown.OthersLabel)} END AS {SqlText.Identifier(breakdown.Alias)}");
            }
            else
            {
                select.Add($"{breakdown.Column.Sql} AS {SqlText.Identifier(breakdown.Alias)}");
            }
        }

        var groupCount = _dimensions.Count + (_breakdown is null ? 0 : 1);
        var groupBy = groupCount == 0 ? "" : " GROUP BY " + string.Join(", ", Enumerable.Range(1, groupCount));

        if (countOnly)
        {
            if (groupCount == 0)
                return Statement("SELECT 1::bigint", new SqlParameterBag());
            return Statement(
                $"WITH {string.Join(", ", ctes)} SELECT COUNT(*) FROM (SELECT {string.Join(", ", select)} FROM b{where}{groupBy}) AS t", bag);
        }

        foreach (var m in _measures)
            select.Add($"{MeasureSql(m, bag)} AS {SqlText.Identifier(m.Alias)}");

        var orderBy = _orderBy.Count > 0 ? " ORDER BY " + string.Join(", ", _orderBy) : "";
        return Statement(
            $"WITH {string.Join(", ", ctes)} SELECT {string.Join(", ", select)} FROM b{where}{groupBy}{orderBy} LIMIT {_limit} OFFSET {_offset}",
            bag);
    }

    private (CompiledStatement?, DateRange?) RenderComparison(QueryComparison comparison)
    {
        if (_mode != QueryModes.Aggregate)
            throw Invalid("So sánh kỳ chỉ dùng cho truy vấn tổng hợp.");
        if (!string.Equals(comparison.Type, "previous_period", StringComparison.OrdinalIgnoreCase))
            throw Invalid($"Kiểu so sánh '{comparison.Type}' chưa được hỗ trợ (previous_period).");

        var index = _filters.FindIndex(f => f.Range is not null
                                            && (comparison.TimeField is null || f.Field == comparison.TimeField));
        if (index < 0)
            return (null, null);

        var previous = _filters[index].Range!.Previous();
        var shifted = _filters.ToList();
        shifted[index] = shifted[index] with { Range = previous };
        return (Render(shifted, countOnly: false), previous);
    }

    private string RenderWhere(IReadOnlyList<FilterClause> filters, SqlParameterBag bag)
        => filters.Count == 0 ? "" : " WHERE " + string.Join(" AND ", filters.Select(f => f.Render(bag, _ctx.TimeZone)));

    private string DimensionSql(DimensionPlan d)
    {
        if (d.Grain is null)
            return d.Column.Sql;
        var tz = SqlText.Quote(_ctx.TimeZone);
        if (d.Column.Type == ExprType.Date)
            return $"DATE_TRUNC('{d.Grain}', {d.Column.Sql})::date";
        return d.Grain == "hour"
            ? $"DATE_TRUNC('hour', {d.Column.Sql}, {tz})"
            : $"(DATE_TRUNC('{d.Grain}', {d.Column.Sql}, {tz}) AT TIME ZONE {tz})::date";
    }

    private string MeasureSql(MeasurePlan m, SqlParameterBag bag)
    {
        if (m.Metric is not null)
            return CompileMetric(m.Metric, bag).Sql;

        var col = m.Column!.Sql;
        return m.Agg switch
        {
            Aggregations.Sum => $"SUM({col})",
            Aggregations.Avg => $"AVG({col})",
            Aggregations.Min => $"MIN({col})",
            Aggregations.Max => $"MAX({col})",
            Aggregations.CountDistinct => $"COUNT(DISTINCT {col})",
            _ => $"COUNT({col})",
        };
    }

    private CompiledExpression CompileMetric(MetricInfo metric, SqlParameterBag bag)
    {
        try
        {
            return ExpressionCompiler.Compile(metric.Expression, new OutputResolver(_meta), bag, ExpressionContext.Aggregate, _exprOptions);
        }
        catch (ExpressionException ex)
        {
            throw new QueryCompileException(ErrorCode.InvalidExpression, $"Chỉ số '{metric.Code}': {ex.DisplayMessage}");
        }
    }

    private List<TabularColumn> ResultColumns()
    {
        var columns = new List<TabularColumn>();
        foreach (var d in _dimensions)
            columns.Add(new TabularColumn
            {
                Key = d.Key,
                Label = d.Column.Label,
                Type = d.DataType,
                Role = d.Column.Role,
                Format = d.Grain is null ? d.Column.Format : $"date:{d.Grain}",
                DisplayType = d.Column.DisplayType,
            });
        if (_breakdown is { } b)
            columns.Add(new TabularColumn
            {
                Key = b.Column.Key,
                Label = b.Column.Label,
                Type = b.Top is null ? b.Column.DataType : DataTypes.Text,
                Role = FieldRoles.Dimension,
                Format = b.Column.Format,
                DisplayType = b.Column.DisplayType,
            });
        foreach (var m in _measures)
            columns.Add(new TabularColumn
            {
                Key = m.Key,
                Label = m.Label,
                Type = m.DataType,
                Role = FieldRoles.Measure,
                Format = m.Format,
            });
        return columns;
    }

    private BaseColumn Column(string field, string path)
        => _meta.Columns.TryGetValue(field ?? "", out var column)
            ? column
            : throw new QueryCompileException(ErrorCode.DataFieldNotFound, $"{path}: trường '{field}' không có trong model.");

    private static CompiledStatement Statement(string sql, SqlParameterBag bag) => new(sql, bag.Items.ToList());

    private static QueryCompileException Invalid(string message) => new(ErrorCode.InvalidQuery, message);

    private static QueryCompileException PiiDenied(BaseColumn column)
        => new(ErrorCode.NoPermission, $"Bạn không có quyền xem dữ liệu cá nhân '{column.Label}'.");

    private sealed class OutputResolver(ModelBase model) : IFieldResolver
    {
        public ResolvedField? Resolve(string name)
            => model.Columns.TryGetValue(name, out var column) ? new ResolvedField(column.Sql, column.Type) : null;
    }
}
