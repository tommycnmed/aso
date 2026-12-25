using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.DataStudio.Query;

public sealed record BaseColumn
{
    public string Key { get; init; } = null!;

    public string Alias { get; init; } = null!;

    public ExprType Type { get; init; }

    public string DataType { get; init; } = null!;

    public string Role { get; init; } = null!;

    public string Label { get; init; } = null!;

    public string? Format { get; init; }

    public string? DisplayType { get; init; }

    public string? DefaultAgg { get; init; }

    public string? SemanticTag { get; init; }

    public bool Hidden { get; init; }

    public bool IsPii { get; init; }

    public string Sql => $"b.{SqlText.Identifier(Alias)}";
}

public sealed record ModelBase(string Sql, IReadOnlyDictionary<string, BaseColumn> Columns, IReadOnlyList<BaseColumn> Ordered);

public sealed partial class ModelBaseBuilder : IFieldResolver
{
    public const int MaxSources = 4;
    public const int MaxJoins = 3;
    public const int MaxOutputFields = 200;

    private const string RawTable = "raw_ingest_records";

    private readonly ModelCompileInput _input;
    private readonly QueryExecutionContext _ctx;
    private SqlParameterBag _bag;
    private readonly IReadOnlyList<string?> _extraFields;
    private readonly ExpressionCompilerOptions _exprOptions;
    private readonly Dictionary<string, SourceInfo> _sources = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Sql, ExprType Type, string? DataType)> _calcs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _rejectConditions = new(StringComparer.Ordinal);
    private SourceInfo _primary = null!;

    private sealed record SourceInfo(string Alias, string SqlAlias, Guid DatasetId,
        IReadOnlyDictionary<string, DatasetFieldInfo> Fields, string Kind = ModelSourceKinds.Dataset,
        string? Table = null, IReadOnlyDictionary<string, string>? TableColumns = null)
    {
        public bool IsTable => Kind == ModelSourceKinds.Table;
    }

    public const string PrimaryIdColumn = "__pid";

    private readonly bool _includePrimaryId;

    private ModelBaseBuilder(ModelCompileInput input, QueryExecutionContext ctx, SqlParameterBag bag, bool includePrimaryId,
        IReadOnlyList<string?>? extraFields)
    {
        _includePrimaryId = includePrimaryId;
        _input = input;
        _ctx = ctx;
        _bag = bag;
        _extraFields = extraFields ?? [];
        _exprOptions = new ExpressionCompilerOptions { TimeZone = ctx.TimeZone };
    }

    public static ModelBase Build(ModelCompileInput input, QueryExecutionContext ctx, SqlParameterBag bag,
        bool includePrimaryId = false, IReadOnlyList<string?>? extraFields = null)
        => new ModelBaseBuilder(input, ctx, bag, includePrimaryId, extraFields).BuildCore();

    public static IReadOnlyList<string?> RlsExtraFields(DataModelDefinition definition)
        => definition.RowSecurity is null
            ? []
            : [definition.RowSecurity.SubTenantField, definition.RowSecurity.DepartmentField];

    private ModelBase BuildCore()
    {
        if (!_input.UsePhysicalTable)
            return BuildVirtualCore();

        var original = _bag;
        _bag = new SqlParameterBag();
        ModelBase meta;
        try
        {
            meta = BuildVirtualCore();
        }
        finally
        {
            _bag = original;
        }
        return BuildPhysical(meta);
    }

    private ModelBase BuildPhysical(ModelBase meta)
    {
        var parts = (_input.PhysicalTable ?? "").Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !SqlText.IsValidIdentifier(parts[0]) || !SqlText.IsValidIdentifier(parts[1]))
            throw Invalid($"Bảng vật lý '{_input.PhysicalTable}' không hợp lệ.");

        var table = $"{SqlText.Identifier(parts[0])}.{SqlText.Identifier(parts[1])}";
        var tenant = _bag.Add(_ctx.TenantId);
        var where = new List<string> { $"m.{SqlText.Identifier("tenant_id")} = {tenant}" };
        var definition = _input.Definition;
        if (_ctx.SubTenantId is not null && !string.IsNullOrWhiteSpace(definition.RowSecurity?.SubTenantField))
            where.Add($"m.{SqlText.Identifier("__rls0")}::text = {_bag.Add(_ctx.SubTenantId)}");
        if (_ctx.DepartmentCodes is not null && !string.IsNullOrWhiteSpace(definition.RowSecurity?.DepartmentField))
            where.Add($"m.{SqlText.Identifier("__rls1")}::text = ANY({_bag.Add(_ctx.DepartmentCodes.ToArray())})");

        var select = meta.Ordered.Select(c => $"m.{SqlText.Identifier(c.Alias)} AS {SqlText.Identifier(c.Alias)}");
        var sql = $"SELECT {string.Join(", ", select)} FROM {table} AS m WHERE {string.Join(" AND ", where)}";
        return new ModelBase(sql, meta.Columns, meta.Ordered);
    }

    private ModelBase BuildVirtualCore()
    {
        var def = _input.Definition;
        RegisterSources(def);

        var tenant = _bag.Add(_ctx.TenantId);
        var from = new StringBuilder();
        from.Append($" FROM {SourceFrom(_primary)} AS {SqlText.Identifier(_primary.SqlAlias)}");
        var where = new List<string> { $"{Col(_primary, "tenant_id")} = {tenant}" };
        if (!_primary.IsTable)
            where.Add($"{Col(_primary, "dataset_id")} = {_bag.Add(_primary.DatasetId)}");
        where.Add($"{Col(_primary, "is_deleted")} = false");

        if (def.Joins.Count > MaxJoins)
            throw Invalid($"Tối đa {MaxJoins} phép nối.");
        var joined = new HashSet<string>(StringComparer.Ordinal);
        foreach (var join in def.Joins)
        {
            if (!_sources.TryGetValue(join.Alias ?? "", out var source) || source == _primary)
                throw Invalid($"Phép nối tham chiếu nguồn '{join.Alias}' không hợp lệ.");
            if (!joined.Add(source.Alias))
                throw Invalid($"Nguồn '{join.Alias}' được nối nhiều lần.");
            var joinType = join.Type?.ToLowerInvariant() switch
            {
                "left" or null => "LEFT JOIN",
                "inner" => "INNER JOIN",
                _ => throw Invalid($"Kiểu nối '{join.Type}' không hợp lệ (left, inner)."),
            };
            if (join.On.Count == 0)
                throw Invalid($"Phép nối '{join.Alias}' cần ít nhất một cặp trường.");

            var conditions = new List<string>
            {
                $"{Col(source, "tenant_id")} = {tenant}",
                $"{Col(source, "is_deleted")} = false",
            };
            if (!source.IsTable)
                conditions.Add($"{Col(source, "dataset_id")} = {_bag.Add(source.DatasetId)}");
            foreach (var pair in join.On)
            {
                if (pair is not { Length: 2 })
                    throw Invalid($"Điều kiện nối của '{join.Alias}' phải là cặp [trường trái, trường phải].");
                var left = ResolveOrThrow(pair[0], $"điều kiện nối '{join.Alias}'");
                var right = ResolveOrThrow(pair[1], $"điều kiện nối '{join.Alias}'");
                if (left.Type != right.Type && !(ExprTypes.IsTemporal(left.Type) && ExprTypes.IsTemporal(right.Type)))
                    throw Invalid($"Không thể nối '{pair[0]}' ({ExprTypes.DisplayName(left.Type)}) với '{pair[1]}' ({ExprTypes.DisplayName(right.Type)}).");
                conditions.Add($"{left.Sql} = {right.Sql}");
            }
            from.Append($" {joinType} {SourceFrom(source)} AS {SqlText.Identifier(source.SqlAlias)} ON {string.Join(" AND ", conditions)}");
        }
        foreach (var source in _sources.Values.Where(s => s != _primary && !joined.Contains(s.Alias)))
            throw Invalid($"Nguồn '{source.Alias}' chưa được nối với nguồn chính.");

        foreach (var (step, index) in def.Steps.Select((s, i) => (s, i)))
        {
            switch (step.Type?.ToLowerInvariant())
            {
                case "filter":
                    where.Add(CompileFilterStep(step, index));
                    break;
                case "calc":
                    CompileCalcStep(step, index);
                    break;
                case "explode" or "union":
                    throw Invalid($"Bước '{step.Type}' (steps[{index}]) chưa được hỗ trợ.");
                default:
                    throw Invalid($"Loại bước '{step.Type}' (steps[{index}]) không hợp lệ.");
            }
        }

        if (def.Output.Count == 0)
            throw Invalid("Model cần ít nhất một cột đầu ra.");
        if (def.Output.Count > MaxOutputFields)
            throw Invalid($"Tối đa {MaxOutputFields} cột đầu ra.");

        var columns = new Dictionary<string, BaseColumn>(StringComparer.Ordinal);
        var ordered = new List<BaseColumn>();
        var select = new List<string>();
        foreach (var output in def.Output)
        {
            if (string.IsNullOrWhiteSpace(output.Key) || columns.ContainsKey(output.Key))
                throw Invalid($"Cột đầu ra '{output.Key}' trống hoặc bị trùng.");
            var column = BuildColumn(output, ordered.Count);
            columns[column.Key] = column;
            ordered.Add(column);
        }
        foreach (var column in ordered)
            select.Add($"{_columnSql[column.Key]} AS {SqlText.Identifier(column.Alias)}");
        if (_includePrimaryId)
            select.Add($"{Col(_primary, "id")} AS {SqlText.Identifier(PrimaryIdColumn)}");
        for (var i = 0; i < _extraFields.Count; i++)
        {
            var name = _extraFields[i];
            var fieldSql = string.IsNullOrWhiteSpace(name)
                ? "NULL::text"
                : $"({ResolveOrThrow(name, $"rowSecurity.extra[{i}]").Sql})::text";
            select.Add($"{fieldSql} AS {SqlText.Identifier($"__rls{i}")}");
        }

        if (def.RowSecurity is { } rls)
        {
            if (_ctx.SubTenantId is not null && !string.IsNullOrWhiteSpace(rls.SubTenantField))
            {
                var field = ResolveOrThrow(rls.SubTenantField, "rowSecurity.subTenantField");
                where.Add($"({field.Sql})::text = {_bag.Add(_ctx.SubTenantId)}");
            }
            if (_ctx.DepartmentCodes is not null && !string.IsNullOrWhiteSpace(rls.DepartmentField))
            {
                var field = ResolveOrThrow(rls.DepartmentField, "rowSecurity.departmentField");
                where.Add($"({field.Sql})::text = ANY({_bag.Add(_ctx.DepartmentCodes.ToArray())})");
            }
        }

        where.AddRange(_rejectConditions.Values);

        var sql = $"SELECT {string.Join(", ", select)}{from} WHERE {string.Join(" AND ", where)}";
        return new ModelBase(sql, columns, ordered);
    }

    private void RegisterSources(DataModelDefinition def)
    {
        if (def.Sources.Count == 0)
            throw Invalid("Model cần ít nhất một nguồn dữ liệu.");
        if (def.Sources.Count > MaxSources)
            throw Invalid($"Tối đa {MaxSources} nguồn dữ liệu.");

        foreach (var source in def.Sources)
        {
            if (string.IsNullOrWhiteSpace(source.Alias) || !AliasPattern().IsMatch(source.Alias))
                throw Invalid($"Bí danh nguồn '{source.Alias}' không hợp lệ (chữ thường, số, gạch dưới; bắt đầu bằng chữ).");
            if (_sources.ContainsKey(source.Alias))
                throw Invalid($"Bí danh nguồn '{source.Alias}' bị trùng.");

            var kind = string.IsNullOrWhiteSpace(source.Kind) ? ModelSourceKinds.Dataset : source.Kind.Trim().ToLowerInvariant();
            SourceInfo info;
            if (kind == ModelSourceKinds.Table)
            {
                info = RegisterTableSource(source);
            }
            else if (kind == ModelSourceKinds.Dataset)
            {
                if (!_input.DatasetFields.TryGetValue(source.DatasetId, out var fields))
                    throw Invalid($"Dataset nguồn của '{source.Alias}' không tồn tại hoặc chưa định nghĩa trường.");
                info = new SourceInfo(source.Alias, "s_" + source.Alias, source.DatasetId,
                    fields.ToDictionary(f => f.Key, StringComparer.Ordinal));
            }
            else
            {
                throw Invalid($"Loại nguồn '{source.Kind}' của '{source.Alias}' không hợp lệ (dataset, table).");
            }

            _sources[source.Alias] = info;
            _primary ??= info;
        }
    }

    private SourceInfo RegisterTableSource(ModelSource source)
    {
        var table = SystemTableCatalog.TryGet(source.Table)
            ?? throw Invalid($"Nguồn '{source.Alias}': bảng '{source.Table}' không nằm trong danh sách bảng hệ thống được phép.");
        if (source.Columns is not { Count: > 0 })
            throw Invalid($"Nguồn '{source.Alias}': khai báo các cột dùng từ bảng '{table.Name}'.");

        var fields = new Dictionary<string, DatasetFieldInfo>(StringComparer.Ordinal);
        var columns = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var column in source.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.Key) || !AliasPattern().IsMatch(column.Key))
                throw Invalid($"Nguồn '{source.Alias}': tên trường '{column.Key}' không hợp lệ (chữ thường, số, gạch dưới).");
            var name = string.IsNullOrWhiteSpace(column.Column) ? column.Key : column.Column.Trim();
            var allowed = table.Find(name)
                ?? throw Invalid($"Nguồn '{source.Alias}': cột '{name}' không thuộc bảng hệ thống '{table.Name}'.");
            if (!columns.TryAdd(column.Key, allowed.Name))
                throw Invalid($"Nguồn '{source.Alias}': trường '{column.Key}' bị khai báo hai lần.");

            var dataType = string.IsNullOrWhiteSpace(column.DataType) ? allowed.DataType : column.DataType!;
            if (!DataTypes.All.Contains(dataType))
                throw Invalid($"Nguồn '{source.Alias}': kiểu dữ liệu '{dataType}' của cột '{column.Key}' không hợp lệ.");
            if (ExprTypes.FromDataType(dataType) != ExprTypes.FromDataType(allowed.DataType))
                throw Invalid($"Nguồn '{source.Alias}': kiểu '{dataType}' không khớp kiểu thật của cột '{name}' ({allowed.DataType}).");

            fields[column.Key] = new DatasetFieldInfo
            {
                Key = column.Key,
                JsonPath = allowed.Name,
                Label = allowed.Label,
                DataType = dataType,
                DisplayType = column.DisplayType ?? allowed.DisplayType,
                SemanticTag = column.SemanticTag,
            };
        }
        return new SourceInfo(source.Alias, "s_" + source.Alias, Guid.Empty, fields,
            ModelSourceKinds.Table, table.Name, columns);
    }

    private static string SourceFrom(SourceInfo source)
        => source.IsTable ? SqlText.Identifier(source.Table!) : RawTable;

    private static string Col(SourceInfo source, string column) => $"{SqlText.Identifier(source.SqlAlias)}.{column}";

    private string CompileFilterStep(ModelStep step, int index)
    {
        if (!string.IsNullOrWhiteSpace(step.Expr))
        {
            var compiled = CompileExpression(step.Expr, $"steps[{index}].expr");
            if (compiled.Type != ExprType.Boolean)
                throw Invalid($"Điều kiện lọc steps[{index}] phải trả về Đúng/Sai.");
            return compiled.Sql;
        }
        if (step.Condition is null)
            throw Invalid($"Bước lọc steps[{index}] cần biểu thức hoặc điều kiện.");
        return RenderCondition(step.Condition, $"steps[{index}].condition", 0);
    }

    private string RenderCondition(ModelCondition condition, string path, int depth)
    {
        if (depth > 5)
            throw Invalid($"{path}: điều kiện lồng quá sâu.");
        if (condition.Conditions is { Count: > 0 } children)
        {
            var logic = condition.Logic?.ToLowerInvariant() switch
            {
                "or" => " OR ",
                "and" or null => " AND ",
                _ => throw Invalid($"{path}: logic '{condition.Logic}' không hợp lệ (and, or)."),
            };
            return "(" + string.Join(logic, children.Select((c, i) => RenderCondition(c, $"{path}.conditions[{i}]", depth + 1))) + ")";
        }

        var field = ResolveOrThrow(condition.Field ?? "", path);
        try
        {
            return FilterClause.Create(condition.Field!, field.Sql, field.Type, condition.Op, condition.Value, _ctx)
                .Render(_bag, _ctx.TimeZone);
        }
        catch (QueryCompileException ex)
        {
            throw Invalid($"{path}: {ex.Message}");
        }
    }

    private void CompileCalcStep(ModelStep step, int index)
    {
        if (string.IsNullOrWhiteSpace(step.Key) || !CalcKeyPattern().IsMatch(step.Key))
            throw Invalid($"Key cột tính steps[{index}] không hợp lệ (chữ thường, số, gạch dưới).");
        if (_calcs.ContainsKey(step.Key) || (_sources.Count == 1 && _primary.Fields.ContainsKey(step.Key)))
            throw Invalid($"Key cột tính '{step.Key}' trùng với trường đã có.");
        if (step.DataType is not null && !DataTypes.All.Contains(step.DataType))
            throw Invalid($"Kiểu dữ liệu '{step.DataType}' của cột '{step.Key}' không hợp lệ.");

        var compiled = CompileExpression(step.Expr, $"steps[{index}].expr ({step.Key})");
        if (step.DataType is not null && compiled.Type != ExprType.Null
            && ExprTypes.FromDataType(step.DataType) != compiled.Type)
            throw Invalid($"Cột tính '{step.Key}' khai báo kiểu {step.DataType} nhưng biểu thức trả về {ExprTypes.DisplayName(compiled.Type)}.");

        _calcs[step.Key] = ($"({compiled.Sql})", compiled.Type, step.DataType);
    }

    private CompiledExpression CompileExpression(string? expr, string path)
    {
        try
        {
            return ExpressionCompiler.Compile(expr, this, _bag, ExpressionContext.Row, _exprOptions);
        }
        catch (ExpressionException ex)
        {
            throw new QueryCompileException(ErrorCode.InvalidExpression, $"{path}: {ex.DisplayMessage}");
        }
    }

    private readonly Dictionary<string, string> _columnSql = new(StringComparer.Ordinal);

    private BaseColumn BuildColumn(ModelOutputField output, int index)
    {
        var role = output.Role?.ToLowerInvariant() ?? "";
        if (!FieldRoles.All.Contains(role))
            throw Invalid($"Vai trò '{output.Role}' của cột '{output.Key}' không hợp lệ.");

        var resolved = ResolveOrThrow(output.Key, "output");
        var sourceField = FindSourceField(output.Key);
        var calcDataType = _calcs.TryGetValue(output.Key, out var calc) ? calc.DataType : null;

        if (role == FieldRoles.Measure && resolved.Type != ExprType.Number)
            throw Invalid($"Cột '{output.Key}' có vai trò chỉ số phải là kiểu Số.");
        if (role == FieldRoles.Time && !ExprTypes.IsTemporal(resolved.Type))
            throw Invalid($"Cột '{output.Key}' có vai trò thời gian phải là kiểu Ngày/Ngày giờ.");
        if (output.DefaultAgg is not null && !Aggregations.All.Contains(output.DefaultAgg))
            throw Invalid($"Hàm tổng hợp mặc định '{output.DefaultAgg}' của cột '{output.Key}' không hợp lệ.");

        var dataType = output.DataType ?? calcDataType ?? sourceField?.DataType ?? ExprTypes.ToDataType(resolved.Type);
        if (!DataTypes.All.Contains(dataType) || (ExprTypes.FromDataType(dataType) != resolved.Type && resolved.Type != ExprType.Null))
            throw Invalid($"Kiểu dữ liệu '{dataType}' không khớp với cột '{output.Key}'.");

        var alias = $"c{index}";
        _columnSql[output.Key] = resolved.Sql;
        return new BaseColumn
        {
            Key = output.Key,
            Alias = alias,
            Type = resolved.Type,
            DataType = dataType,
            Role = role,
            Label = output.Label ?? sourceField?.Label ?? output.Key,
            Format = output.Format,
            DisplayType = output.DisplayType ?? sourceField?.DisplayType,
            DefaultAgg = output.DefaultAgg,
            SemanticTag = output.SemanticTag ?? sourceField?.SemanticTag,
            Hidden = output.Hidden,
            IsPii = output.IsPii || (sourceField?.IsPii ?? false),
        };
    }

    public ResolvedField? Resolve(string name)
    {
        if (_calcs.TryGetValue(name, out var calc))
            return new ResolvedField(calc.Sql, calc.Type);

        var (source, key) = SplitFieldName(name);
        if (source is null)
            return null;

        switch (key)
        {
            case "_id":
                return new ResolvedField($"{Col(source, "id")}::text", ExprType.Text);
            case "_external_id":
                return source.IsTable ? null : new ResolvedField(Col(source, "external_id"), ExprType.Text);
            case "_received_at":
                return new ResolvedField(Col(source, source.IsTable ? "created" : "received_at"), ExprType.DateTime);
        }

        if (!source.Fields.TryGetValue(key, out var field))
            return null;
        return new ResolvedField(FieldSql(source, field), ExprTypes.FromDataType(field.DataType));
    }

    private (SourceInfo? Source, string Key) SplitFieldName(string name)
    {
        var dot = name.IndexOf('.');
        if (dot < 0)
            return _sources.Count == 1 ? (_primary, name) : (null, name);
        var alias = name[..dot];
        return _sources.TryGetValue(alias, out var source) ? (source, name[(dot + 1)..]) : (null, name);
    }

    private DatasetFieldInfo? FindSourceField(string name)
    {
        var (source, key) = SplitFieldName(name);
        return source is not null && source.Fields.TryGetValue(key, out var field) ? field : null;
    }

    private ResolvedField ResolveOrThrow(string name, string path)
        => Resolve(name) ?? throw new QueryCompileException(ErrorCode.DataFieldNotFound, $"{path}: trường '{name}' không tồn tại.");

    private string FieldSql(SourceInfo source, DatasetFieldInfo field)
    {
        if (source.IsTable)
            return Col(source, field.JsonPath);

        var raw = JsonPathSql.Accessor(Col(source, "payload"), field.JsonPath);
        var typed = DatasetFieldSql.Typed(raw, field, _ctx.TimeZone);

        switch (field.OnError)
        {
            case CastErrorPolicies.Default when field.DefaultValue is not null:
                return $"COALESCE({typed}, {_bag.Add(DatasetFieldSql.ParseDefault(field))})";
            case CastErrorPolicies.RejectRow:
                _rejectConditions.TryAdd($"{source.Alias}.{field.Key}", DatasetFieldSql.IsValid(raw, typed));
                return typed;
            default:
                return typed;
        }
    }

    private static QueryCompileException Invalid(string message) => new(ErrorCode.InvalidModelDefinition, message);

    [GeneratedRegex("^[a-z][a-z0-9_]{0,29}$")]
    private static partial Regex AliasPattern();

    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$")]
    private static partial Regex CalcKeyPattern();

}

public static class JsonPathSql
{
    public static string Accessor(string payloadSql, string jsonPath)
    {
        var segments = Parse(jsonPath);
        var sb = new StringBuilder(payloadSql);
        foreach (var segment in segments)
            sb.Append(segment is int index ? $" -> {index}" : $" -> {SqlText.Quote((string)segment)}");
        return "(" + sb + ")";
    }

    public static IReadOnlyList<object> Parse(string jsonPath)
    {
        if (string.IsNullOrWhiteSpace(jsonPath) || jsonPath.Length > 500)
            throw Invalid(jsonPath);
        if (!jsonPath.StartsWith('$'))
            return [jsonPath];

        var segments = new List<object>();
        var i = 1;
        while (i < jsonPath.Length)
        {
            if (jsonPath[i] == '.')
            {
                var start = ++i;
                while (i < jsonPath.Length && jsonPath[i] != '.' && jsonPath[i] != '[')
                    i++;
                if (i == start)
                    throw Invalid(jsonPath);
                segments.Add(jsonPath[start..i]);
            }
            else if (jsonPath[i] == '[')
            {
                var close = jsonPath.IndexOf(']', i);
                if (close < 0)
                    throw Invalid(jsonPath);
                var inner = jsonPath[(i + 1)..close];
                if (inner.Length >= 2 && inner[0] == '\'' && inner[^1] == '\'')
                    segments.Add(inner[1..^1]);
                else if (int.TryParse(inner, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
                    segments.Add(index);
                else
                    throw Invalid(jsonPath);
                i = close + 1;
            }
            else
            {
                throw Invalid(jsonPath);
            }
        }
        if (segments.Count == 0)
            throw Invalid(jsonPath);
        return segments;
    }

    private static QueryCompileException Invalid(string path)
        => new(ErrorCode.InvalidModelDefinition, $"Json path '{path}' không hợp lệ.");
}
