using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AppCore.Application.Features.DataStudio.Expressions;

public sealed class ExpressionCompiler
{
    private static readonly HashSet<string> AggregateFunctions =
        ["SUM", "AVG", "MIN", "MAX", "COUNT", "COUNT_DISTINCT", "SUM_IF", "COUNT_IF"];

    private static readonly HashSet<string> DateUnits = ["day", "week", "month", "quarter", "year"];

    private readonly string _source;
    private readonly IFieldResolver _resolver;
    private readonly SqlParameterBag _parameters;
    private readonly ExpressionContext _context;
    private readonly string _tz;

    private ExpressionCompiler(string source, IFieldResolver resolver, SqlParameterBag parameters,
        ExpressionContext context, ExpressionCompilerOptions options)
    {
        if (!SqlText.IsValidTimeZone(options.TimeZone))
            throw new ArgumentException($"Múi giờ không hợp lệ: {options.TimeZone}");
        _source = source;
        _resolver = resolver;
        _parameters = parameters;
        _context = context;
        _tz = SqlText.Quote(options.TimeZone);
    }

    public static IReadOnlyList<string> SupportedFunctions { get; } =
    [
        "ROUND", "ABS", "FLOOR", "CEIL", "IF", "COALESCE", "RATIO",
        "CONCAT", "LOWER", "UPPER", "TRIM", "LEFT", "RIGHT", "LENGTH", "CONTAINS", "REPLACE",
        "DATE", "DATE_TRUNC", "DATE_DIFF", "NOW", "TODAY", "YEAR", "QUARTER", "MONTH", "DAY",
        "SUM", "AVG", "MIN", "MAX", "COUNT", "COUNT_DISTINCT", "SUM_IF", "COUNT_IF",
    ];

    public static CompiledExpression Compile(string? source, IFieldResolver resolver, SqlParameterBag parameters,
        ExpressionContext context, ExpressionCompilerOptions? options = null)
    {
        var node = ExpressionParser.Parse(source);
        var compiler = new ExpressionCompiler(source!, resolver, parameters, context, options ?? new ExpressionCompilerOptions());
        var result = compiler.Visit(node, insideAggregate: false);

        if (context == ExpressionContext.Aggregate && result.BareField is { } bare)
            throw compiler.Error(
                $"Trường '{bare.Name}' phải nằm trong hàm tổng hợp (SUM, AVG, COUNT...).", bare.Position);

        return new CompiledExpression(result.Sql, result.Type, result.HasAggregate);
    }

    private sealed record Typed(string Sql, ExprType Type, bool HasAggregate = false, FieldNode? BareField = null, bool IsLiteral = false);

    private Typed Visit(ExprNode node, bool insideAggregate) => node switch
    {
        LiteralNode literal => VisitLiteral(literal),
        FieldNode field => VisitField(field, insideAggregate),
        UnaryNode unary => VisitUnary(unary, insideAggregate),
        BinaryNode binary => VisitBinary(binary, insideAggregate),
        CallNode call => VisitCall(call, insideAggregate),
        CaseNode @case => VisitCase(@case, insideAggregate),
        IsNullNode isNull => VisitIsNull(isNull, insideAggregate),
        InNode @in => VisitIn(@in, insideAggregate),
        _ => throw Error("Cú pháp không được hỗ trợ.", node.Position),
    };

    private Typed VisitLiteral(LiteralNode node) => node.Kind switch
    {
        LiteralKind.Number => new Typed(_parameters.Add((decimal)node.Value!), ExprType.Number, IsLiteral: true),
        LiteralKind.Text => new Typed(_parameters.Add((string)node.Value!), ExprType.Text, IsLiteral: true),
        LiteralKind.Boolean => new Typed((bool)node.Value! ? "TRUE" : "FALSE", ExprType.Boolean, IsLiteral: true),
        _ => new Typed("NULL", ExprType.Null, IsLiteral: true),
    };

    private Typed VisitField(FieldNode node, bool insideAggregate)
    {
        var resolved = _resolver.Resolve(node.Name)
            ?? throw Error($"Trường '{node.Name}' không tồn tại.", node.Position);
        return new Typed(resolved.Sql, resolved.Type, BareField: insideAggregate ? null : node);
    }

    private Typed VisitUnary(UnaryNode node, bool insideAggregate)
    {
        var operand = Visit(node.Operand, insideAggregate);
        if (node.Op == "-")
        {
            RequireType(operand, node.Operand, "dấu '-'", ExprType.Number);
            return operand with { Sql = $"(-{operand.Sql})", Type = ExprType.Number, IsLiteral = false };
        }

        RequireType(operand, node.Operand, "NOT", ExprType.Boolean);
        return operand with { Sql = $"(NOT {operand.Sql})", Type = ExprType.Boolean, IsLiteral = false };
    }

    private Typed VisitBinary(BinaryNode node, bool insideAggregate)
    {
        var left = Visit(node.Left, insideAggregate);
        var right = Visit(node.Right, insideAggregate);

        switch (node.Op)
        {
            case "+" or "-" or "*" or "/" or "%":
            {
                RequireType(left, node.Left, $"toán tử '{node.Op}'", ExprType.Number);
                RequireType(right, node.Right, $"toán tử '{node.Op}'", ExprType.Number);
                var sql = node.Op switch
                {
                    "/" => $"(({left.Sql})::numeric / NULLIF({right.Sql}, 0))",
                    "%" => $"MOD({left.Sql}, NULLIF({right.Sql}, 0))",
                    _ => $"({left.Sql} {node.Op} {right.Sql})",
                };
                return Combine(sql, ExprType.Number, left, right);
            }
            case "AND" or "OR":
                RequireType(left, node.Left, node.Op, ExprType.Boolean);
                RequireType(right, node.Right, node.Op, ExprType.Boolean);
                return Combine($"({left.Sql} {node.Op} {right.Sql})", ExprType.Boolean, left, right);
            default:
            {
                if (left.Type == ExprType.Null || right.Type == ExprType.Null)
                    throw Error("Dùng IS NULL / IS NOT NULL để so sánh với NULL.", node.Position);

                (left, right) = CoerceTemporalLiterals(left, node.Left, right, node.Right);
                if (!Comparable(left.Type, right.Type))
                    throw Error(
                        $"Không thể so sánh {ExprTypes.DisplayName(left.Type)} với {ExprTypes.DisplayName(right.Type)}.",
                        node.Position);
                if (left.Type == ExprType.Json)
                    throw Error("Không thể so sánh giá trị JSON.", node.Position);

                var op = node.Op == "!=" ? "<>" : node.Op;
                return Combine($"({left.Sql} {op} {right.Sql})", ExprType.Boolean, left, right);
            }
        }
    }

    private Typed VisitIsNull(IsNullNode node, bool insideAggregate)
    {
        var operand = Visit(node.Operand, insideAggregate);
        var sql = node.Negated ? $"({operand.Sql} IS NOT NULL)" : $"({operand.Sql} IS NULL)";
        return operand with { Sql = sql, Type = ExprType.Boolean, IsLiteral = false };
    }

    private Typed VisitIn(InNode node, bool insideAggregate)
    {
        var operand = Visit(node.Operand, insideAggregate);
        var items = new List<Typed>();
        foreach (var itemNode in node.Items)
        {
            if (itemNode is not LiteralNode)
                throw Error("Danh sách IN chỉ chứa giá trị cố định.", itemNode.Position);
            var (_, item) = CoerceTemporalLiterals(operand, node.Operand, Visit(itemNode, insideAggregate), itemNode);
            if (item.Type == ExprType.Null || !Comparable(operand.Type, item.Type))
                throw Error($"Giá trị trong IN phải có kiểu {ExprTypes.DisplayName(operand.Type)}.", itemNode.Position);
            items.Add(item);
        }

        var keyword = node.Negated ? "NOT IN" : "IN";
        return operand with
        {
            Sql = $"({operand.Sql} {keyword} ({string.Join(", ", items.Select(i => i.Sql))}))",
            Type = ExprType.Boolean,
            IsLiteral = false,
        };
    }

    private Typed VisitCase(CaseNode node, bool insideAggregate)
    {
        var parts = new List<Typed>();
        var results = new List<(Typed Value, ExprNode Node)>();
        var sql = "CASE";
        foreach (var when in node.Whens)
        {
            var condition = Visit(when.Condition, insideAggregate);
            RequireType(condition, when.Condition, "WHEN", ExprType.Boolean);
            var result = Visit(when.Result, insideAggregate);
            parts.Add(condition);
            parts.Add(result);
            results.Add((result, when.Result));
            sql += $" WHEN {condition.Sql} THEN {result.Sql}";
        }
        if (node.Else is not null)
        {
            var elseResult = Visit(node.Else, insideAggregate);
            parts.Add(elseResult);
            results.Add((elseResult, node.Else));
            sql += $" ELSE {elseResult.Sql}";
        }

        var type = Unify(results, node.Position);
        return Combine(sql + " END", type, [.. parts]);
    }

    private Typed VisitCall(CallNode node, bool insideAggregate)
    {
        var isAggregate = AggregateFunctions.Contains(node.Name);
        if (isAggregate)
        {
            if (_context == ExpressionContext.Row)
                throw Error($"Không dùng hàm tổng hợp {node.Name} trong cột tính toán.", node.Position);
            if (insideAggregate)
                throw Error($"Không lồng hàm tổng hợp {node.Name} trong hàm tổng hợp khác.", node.Position);
        }

        var args = node.Name is "DATE_TRUNC" or "DATE_DIFF"
            ? []
            : node.Args.Select(a => Visit(a, insideAggregate || isAggregate)).ToList();

        Typed Arg(int index) => args[index];

        switch (node.Name)
        {
            case "ROUND":
                RequireArgs(node, 1, 2);
                RequireType(Arg(0), node.Args[0], "ROUND", ExprType.Number);
                if (args.Count == 2)
                {
                    RequireType(Arg(1), node.Args[1], "ROUND", ExprType.Number);
                    return Combine($"ROUND(({Arg(0).Sql})::numeric, ({Arg(1).Sql})::int)", ExprType.Number, [.. args]);
                }
                return Combine($"ROUND(({Arg(0).Sql})::numeric)", ExprType.Number, [.. args]);

            case "ABS" or "FLOOR" or "CEIL":
                RequireArgs(node, 1, 1);
                RequireType(Arg(0), node.Args[0], node.Name, ExprType.Number);
                return Combine($"{node.Name}({Arg(0).Sql})", ExprType.Number, [.. args]);

            case "IF":
            {
                RequireArgs(node, 3, 3);
                RequireType(Arg(0), node.Args[0], "IF", ExprType.Boolean);
                var type = Unify([(Arg(1), node.Args[1]), (Arg(2), node.Args[2])], node.Position);
                return Combine($"(CASE WHEN {Arg(0).Sql} THEN {Arg(1).Sql} ELSE {Arg(2).Sql} END)", type, [.. args]);
            }

            case "COALESCE":
            {
                RequireArgs(node, 2, 20);
                var type = Unify(args.Select((a, i) => (a, node.Args[i])).ToList(), node.Position);
                return Combine($"COALESCE({string.Join(", ", args.Select(a => a.Sql))})", type, [.. args]);
            }

            case "RATIO":
                RequireArgs(node, 2, 2);
                RequireType(Arg(0), node.Args[0], "RATIO", ExprType.Number);
                RequireType(Arg(1), node.Args[1], "RATIO", ExprType.Number);
                return Combine($"(({Arg(0).Sql})::numeric / NULLIF({Arg(1).Sql}, 0))", ExprType.Number, [.. args]);

            case "CONCAT":
                RequireArgs(node, 1, 20);
                foreach (var (arg, i) in args.Select((a, i) => (a, i)))
                    if (arg.Type == ExprType.Json)
                        throw Error("CONCAT không nhận giá trị JSON.", node.Args[i].Position);
                return Combine($"CONCAT({string.Join(", ", args.Select(a => a.Sql))})", ExprType.Text, [.. args]);

            case "LOWER" or "UPPER" or "TRIM":
                RequireArgs(node, 1, 1);
                RequireType(Arg(0), node.Args[0], node.Name, ExprType.Text);
                return Combine($"{(node.Name == "TRIM" ? "BTRIM" : node.Name)}({Arg(0).Sql})", ExprType.Text, [.. args]);

            case "LENGTH":
                RequireArgs(node, 1, 1);
                RequireType(Arg(0), node.Args[0], "LENGTH", ExprType.Text);
                return Combine($"CHAR_LENGTH({Arg(0).Sql})", ExprType.Number, [.. args]);

            case "LEFT" or "RIGHT":
                RequireArgs(node, 2, 2);
                RequireType(Arg(0), node.Args[0], node.Name, ExprType.Text);
                RequireType(Arg(1), node.Args[1], node.Name, ExprType.Number);
                return Combine($"{node.Name}({Arg(0).Sql}, ({Arg(1).Sql})::int)", ExprType.Text, [.. args]);

            case "CONTAINS":
                RequireArgs(node, 2, 2);
                RequireType(Arg(0), node.Args[0], "CONTAINS", ExprType.Text);
                RequireType(Arg(1), node.Args[1], "CONTAINS", ExprType.Text);
                return Combine($"(STRPOS(LOWER({Arg(0).Sql}), LOWER({Arg(1).Sql})) > 0)", ExprType.Boolean, [.. args]);

            case "REPLACE":
                RequireArgs(node, 3, 3);
                for (var i = 0; i < 3; i++)
                    RequireType(Arg(i), node.Args[i], "REPLACE", ExprType.Text);
                return Combine($"REPLACE({Arg(0).Sql}, {Arg(1).Sql}, {Arg(2).Sql})", ExprType.Text, [.. args]);

            case "DATE":
                RequireArgs(node, 1, 1);
                return Combine(ToDateSql(Arg(0), node.Args[0], "DATE"), ExprType.Date, [.. args]);

            case "YEAR" or "QUARTER" or "MONTH" or "DAY":
                RequireArgs(node, 1, 1);
                return Combine($"EXTRACT({node.Name} FROM {ToDateSql(Arg(0), node.Args[0], node.Name)})::int",
                    ExprType.Number, [.. args]);

            case "NOW":
                RequireArgs(node, 0, 0);
                return new Typed("now()", ExprType.DateTime);

            case "TODAY":
                RequireArgs(node, 0, 0);
                return new Typed($"(now() AT TIME ZONE {_tz})::date", ExprType.Date);

            case "DATE_TRUNC":
            {
                RequireArgs(node, 2, 2);
                var unit = DateUnit(node, allowHour: true);
                var value = Visit(node.Args[1], insideAggregate);
                if (value.Type == ExprType.Date)
                {
                    if (unit == "hour")
                        throw Error("Không cắt theo giờ với giá trị Ngày.", node.Args[0].Position);
                    return Combine($"DATE_TRUNC('{unit}', {value.Sql})::date", ExprType.Date, value);
                }
                RequireType(value, node.Args[1], "DATE_TRUNC", ExprType.DateTime);
                return Combine($"DATE_TRUNC('{unit}', {value.Sql}, {_tz})", ExprType.DateTime, value);
            }

            case "DATE_DIFF":
            {
                RequireArgs(node, 3, 3);
                var unit = DateUnit(node, allowHour: false);
                var from = Visit(node.Args[1], insideAggregate);
                var to = Visit(node.Args[2], insideAggregate);
                var a = ToDateSql(from, node.Args[1], "DATE_DIFF");
                var b = ToDateSql(to, node.Args[2], "DATE_DIFF");
                var age = $"AGE(({b})::timestamp, ({a})::timestamp)";
                var sql = unit switch
                {
                    "day" => $"(({b}) - ({a}))",
                    "week" => $"FLOOR((({b}) - ({a})) / 7.0)",
                    "month" => $"(EXTRACT(YEAR FROM {age}) * 12 + EXTRACT(MONTH FROM {age}))",
                    "quarter" => $"FLOOR((EXTRACT(YEAR FROM {age}) * 12 + EXTRACT(MONTH FROM {age})) / 3)",
                    _ => $"EXTRACT(YEAR FROM {age})",
                };
                return Combine(sql, ExprType.Number, from, to);
            }

            case "SUM" or "AVG":
                RequireArgs(node, 1, 1);
                RequireType(Arg(0), node.Args[0], node.Name, ExprType.Number);
                return Aggregate($"{node.Name}({Arg(0).Sql})", ExprType.Number, args);

            case "MIN" or "MAX":
                RequireArgs(node, 1, 1);
                if (Arg(0).Type is ExprType.Boolean or ExprType.Json or ExprType.Null)
                    throw Error($"{node.Name} không áp dụng cho kiểu {ExprTypes.DisplayName(Arg(0).Type)}.", node.Args[0].Position);
                return Aggregate($"{node.Name}({Arg(0).Sql})", Arg(0).Type, args);

            case "COUNT":
                RequireArgs(node, 0, 1);
                return Aggregate(args.Count == 0 ? "COUNT(*)" : $"COUNT({Arg(0).Sql})", ExprType.Number, args);

            case "COUNT_DISTINCT":
                RequireArgs(node, 1, 1);
                return Aggregate($"COUNT(DISTINCT {Arg(0).Sql})", ExprType.Number, args);

            case "SUM_IF":
                RequireArgs(node, 2, 2);
                RequireType(Arg(0), node.Args[0], "SUM_IF", ExprType.Boolean);
                RequireType(Arg(1), node.Args[1], "SUM_IF", ExprType.Number);
                return Aggregate($"SUM(CASE WHEN {Arg(0).Sql} THEN {Arg(1).Sql} END)", ExprType.Number, args);

            case "COUNT_IF":
                RequireArgs(node, 1, 1);
                RequireType(Arg(0), node.Args[0], "COUNT_IF", ExprType.Boolean);
                return Aggregate($"COUNT(CASE WHEN {Arg(0).Sql} THEN 1 END)", ExprType.Number, args);

            default:
                throw Error($"Hàm '{node.Name}' không được hỗ trợ.", node.Position);
        }
    }

    private Typed Aggregate(string sql, ExprType type, List<Typed> args)
        => new(sql, type, HasAggregate: true);

    private string DateUnit(CallNode node, bool allowHour)
    {
        if (node.Args.Count == 0 || node.Args[0] is not LiteralNode { Kind: LiteralKind.Text, Value: string unit })
            throw Error($"Tham số đầu của {node.Name} là đơn vị thời gian dạng chuỗi, ví dụ 'month'.", node.Position);
        unit = unit.ToLowerInvariant();
        if (!DateUnits.Contains(unit) && !(allowHour && unit == "hour"))
            throw Error($"Đơn vị thời gian '{unit}' không hợp lệ (day, week, month, quarter, year).", node.Args[0].Position);
        return unit;
    }

    private string ToDateSql(Typed value, ExprNode node, string function) => value.Type switch
    {
        ExprType.Date => value.Sql,
        ExprType.DateTime => $"({value.Sql} AT TIME ZONE {_tz})::date",
        ExprType.Text => $"dh_try_date(to_jsonb({value.Sql}), 'auto', {_tz})",
        _ => throw Error($"{function} cần giá trị Ngày hoặc Ngày giờ, nhận {ExprTypes.DisplayName(value.Type)}.", node.Position),
    };

    private (Typed Left, Typed Right) CoerceTemporalLiterals(Typed left, ExprNode leftNode, Typed right, ExprNode rightNode)
    {
        if (ExprTypes.IsTemporal(left.Type) && right is { Type: ExprType.Text, IsLiteral: true })
            right = ToTemporalLiteral(rightNode, left.Type);
        else if (ExprTypes.IsTemporal(right.Type) && left is { Type: ExprType.Text, IsLiteral: true })
            left = ToTemporalLiteral(leftNode, right.Type);
        return (left, right);
    }

    private Typed ToTemporalLiteral(ExprNode node, ExprType target)
    {
        var text = (string)((LiteralNode)node).Value!;
        if (target == ExprType.Date && DateOnly.TryParseExact(text, ["yyyy-MM-dd", "dd/MM/yyyy"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return new Typed(_parameters.Add(date), ExprType.Date, IsLiteral: true);
        if (target == ExprType.DateTime && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var dateTime))
            return new Typed(_parameters.Add(dateTime.ToUniversalTime()), ExprType.DateTime, IsLiteral: true);
        throw Error($"'{text}' không phải ngày hợp lệ (yyyy-MM-dd).", node.Position);
    }

    private static bool Comparable(ExprType a, ExprType b)
        => a == b || (ExprTypes.IsTemporal(a) && ExprTypes.IsTemporal(b));

    private ExprType Unify(IReadOnlyList<(Typed Value, ExprNode Node)> values, int position)
    {
        ExprType? result = null;
        foreach (var (value, node) in values)
        {
            if (value.Type == ExprType.Null)
                continue;
            if (result is null || result == value.Type)
            {
                result = value.Type;
                continue;
            }
            if (ExprTypes.IsTemporal(result.Value) && ExprTypes.IsTemporal(value.Type))
            {
                result = ExprType.DateTime;
                continue;
            }
            throw Error(
                $"Các nhánh trả về kiểu khác nhau ({ExprTypes.DisplayName(result.Value)} và {ExprTypes.DisplayName(value.Type)}).",
                node.Position);
        }
        return result ?? ExprType.Null;
    }

    private void RequireType(Typed value, ExprNode node, string usage, ExprType expected)
    {
        if (value.Type != expected && value.Type != ExprType.Null)
            throw Error(
                $"{usage} cần giá trị {ExprTypes.DisplayName(expected)}, nhận {ExprTypes.DisplayName(value.Type)}.",
                node.Position);
    }

    private void RequireArgs(CallNode node, int min, int max)
    {
        if (node.Args.Count < min || node.Args.Count > max)
        {
            var expected = min == max ? $"{min}" : $"{min}–{max}";
            throw Error($"Hàm {node.Name} cần {expected} tham số, nhận {node.Args.Count}.", node.Position);
        }
    }

    private static Typed Combine(string sql, ExprType type, params Typed[] parts)
        => new(sql, type,
            HasAggregate: parts.Any(p => p.HasAggregate),
            BareField: parts.Select(p => p.BareField).FirstOrDefault(f => f is not null));

    private ExpressionException Error(string message, int position) => new(message, _source, position);
}
