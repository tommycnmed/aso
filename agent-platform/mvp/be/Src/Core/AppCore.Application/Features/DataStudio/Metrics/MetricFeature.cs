using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DataStudio.Metrics;

public sealed record MetricDto
{
    public Guid Id { get; init; }
    public Guid? ModelId { get; init; }
    public string Code { get; init; } = null!;
    public string Label { get; init; } = null!;
    public string Expression { get; init; } = null!;
    public string? Format { get; init; }
    public string? Description { get; init; }
    public string Status { get; init; } = "active";
}

public sealed record ExpressionValidationDto
{
    public bool Valid { get; init; }
    public string? DataType { get; init; }
    public string? Error { get; init; }
    public int? Line { get; init; }
    public int? Column { get; init; }
}

public sealed record FieldValueDto(object? Value, long Count);

public sealed record GetMetricsQuery(Guid? ModelId = null, bool IncludeShared = true) : IRequest<BaseResult<List<MetricDto>>>;

public sealed record SaveMetricCommand : IRequest<BaseResult<MetricDto>>
{
    public Guid? Id { get; set; }
    public Guid? ModelId { get; init; }
    public string Code { get; init; } = null!;
    public string Label { get; init; } = null!;
    public string Expression { get; init; } = null!;
    public string? Format { get; init; }
    public string? Description { get; init; }
    public string Status { get; init; } = "active";
}

public sealed record DeleteMetricCommand(Guid Id) : IRequest<BaseResult>;

public sealed record ValidateExpressionQuery : IRequest<BaseResult<ExpressionValidationDto>>
{
    public Guid ModelId { get; init; }
    public string Expression { get; init; } = null!;
    public string Context { get; init; } = "row";
    public int? StepIndex { get; init; }
}

public sealed record GetFieldValuesQuery : IRequest<BaseResult<List<FieldValueDto>>>
{
    public Guid ModelId { get; init; }
    public string Field { get; init; } = null!;
    public string? Search { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public bool UseDraft { get; init; }
    public List<QueryFilter>? ExtraFilters { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public ViewerDataScope? Scope { get; init; }
}

public sealed record AdminQueryCommand : IRequest<BaseResult<TabularResult>>
{
    public Guid ModelId { get; init; }
    public bool UseDraft { get; init; }
    public QuerySpec Spec { get; init; } = new();
}

public sealed class GetMetricsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetMetricsQuery, BaseResult<List<MetricDto>>>
{
    public async Task<BaseResult<List<MetricDto>>> Handle(GetMetricsQuery request, CancellationToken ct)
    {
        var query = uow.Repository<Metric>().GetQueryable(x => !x.IsDeleted);
        if (request.ModelId is { } modelId)
            query = request.IncludeShared
                ? query.Where(x => x.ModelId == modelId || x.ModelId == null)
                : query.Where(x => x.ModelId == modelId);
        var metrics = await query.OrderBy(x => x.Code).ToListAsync(ct);
        return BaseResult<List<MetricDto>>.Ok(metrics.Select(MetricRules.ToDto).ToList());
    }
}

public sealed partial class SaveMetricHandler(IApplicationUnitOfWork uow, ITenantContext tenantContext)
    : IRequestHandler<SaveMetricCommand, BaseResult<MetricDto>>
{
    public async Task<BaseResult<MetricDto>> Handle(SaveMetricCommand request, CancellationToken ct)
    {
        var code = request.Code?.Trim() ?? "";
        if (!CodePattern().IsMatch(code))
            return BaseResult<MetricDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Mã chỉ số chỉ gồm chữ thường, số, gạch dưới.", "code"));
        if (string.IsNullOrWhiteSpace(request.Label))
            return BaseResult<MetricDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Tên chỉ số bắt buộc.", "label"));
        if (request.Status is not ("active" or "deprecated"))
            return BaseResult<MetricDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Trạng thái phải là active hoặc deprecated.", "status"));

        if (request.ModelId is { } modelId)
        {
            var validation = await ExpressionValidator.ValidateAsync(uow, tenantContext, modelId, request.Expression, "aggregate", null, ct);
            if (!validation.Valid)
                return BaseResult<MetricDto>.Failure(new Error(ErrorCode.InvalidExpression, validation.Error, "expression"));
            if (validation.DataType is not (DataTypes.Decimal or DataTypes.Integer))
                return BaseResult<MetricDto>.Failure(new Error(ErrorCode.InvalidExpression, "Chỉ số phải trả về kiểu Số.", "expression"));
        }
        else
        {
            try
            {
                ExpressionParser.Parse(request.Expression);
            }
            catch (ExpressionException ex)
            {
                return BaseResult<MetricDto>.Failure(new Error(ErrorCode.InvalidExpression, ex.DisplayMessage, "expression"));
            }
        }

        var repo = uow.Repository<Metric>();
        var duplicate = await repo.GetQueryable(x => x.Code == code && x.ModelId == request.ModelId && !x.IsDeleted && x.Id != request.Id)
            .AnyAsync(ct);
        if (duplicate)
            return BaseResult<MetricDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Mã chỉ số '{code}' đã tồn tại.", "code"));

        Metric entity;
        if (request.Id is { } id)
        {
            var found = await repo.GetQueryable(x => x.Id == id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
            if (found is null)
                return BaseResult<MetricDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy chỉ số."));
            entity = found;
        }
        else
        {
            entity = new Metric { Id = Guid.NewGuid() };
        }
        entity.ModelId = request.ModelId;
        entity.Code = code;
        entity.Label = request.Label.Trim();
        entity.Expression = request.Expression;
        entity.Format = request.Format;
        entity.Description = request.Description;
        entity.Status = request.Status;

        if (request.Id is null)
            await repo.AddAsync(entity, ct);
        else
            await repo.UpdateAsync(entity, ct);
        await uow.SaveChangesAsync();
        return BaseResult<MetricDto>.Ok(MetricRules.ToDto(entity));
    }

    [GeneratedRegex("^[a-z][a-z0-9_]{0,99}$")]
    private static partial Regex CodePattern();
}

public sealed class DeleteMetricHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<DeleteMetricCommand, BaseResult>
{
    public async Task<BaseResult> Handle(DeleteMetricCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<Metric>();
        var metric = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (metric is null)
            return BaseResult.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy chỉ số."));
        var used = await uow.Repository<DataDependency>()
            .GetQueryable(x => x.TargetType == DependencyTypes.Metric && x.TargetId == metric.Id && !x.IsDeleted)
            .AnyAsync(ct);
        if (used)
            return BaseResult.Failure(new Error(ErrorCode.BadRequest, "Chỉ số đang được widget sử dụng — chuyển sang deprecated thay vì xoá."));
        await repo.SoftDeleteAsync(metric, user.UserName ?? user.UserId, ct);
        await uow.SaveChangesAsync();
        return BaseResult.Ok();
    }
}

public sealed class ValidateExpressionHandler(IApplicationUnitOfWork uow, ITenantContext tenantContext)
    : IRequestHandler<ValidateExpressionQuery, BaseResult<ExpressionValidationDto>>
{
    public async Task<BaseResult<ExpressionValidationDto>> Handle(ValidateExpressionQuery request, CancellationToken ct)
    {
        if (request.Context is not ("row" or "aggregate"))
            return BaseResult<ExpressionValidationDto>.Failure(new Error(ErrorCode.BadRequest, "context phải là row hoặc aggregate."));
        var exists = await uow.Repository<DataModel>().GetQueryable(x => x.Id == request.ModelId && !x.IsDeleted).AnyAsync(ct);
        if (!exists)
            return BaseResult<ExpressionValidationDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy mô hình dữ liệu."));
        return BaseResult<ExpressionValidationDto>.Ok(await ExpressionValidator.ValidateAsync(
            uow, tenantContext, request.ModelId, request.Expression, request.Context, request.StepIndex, ct));
    }
}

public sealed class GetFieldValuesHandler(IModelQueryService queryService)
    : IRequestHandler<GetFieldValuesQuery, BaseResult<List<FieldValueDto>>>
{
    public async Task<BaseResult<List<FieldValueDto>>> Handle(GetFieldValuesQuery request, CancellationToken ct)
    {
        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var filters = new List<QueryFilter> { new() { Field = request.Field, Op = FilterOperators.NotNull } };
        if (!string.IsNullOrWhiteSpace(request.Search))
            filters.Add(new QueryFilter { Field = request.Field, Op = FilterOperators.Contains, Value = JsonSerializer.SerializeToElement(request.Search.Trim()) });
        if (request.ExtraFilters is { Count: > 0 } extra)
            filters.AddRange(extra);

        var scope = request.Scope ?? ViewerDataScope.Unrestricted;
        var result = await queryService.ExecuteAsync(new ModelQueryRequest
        {
            ModelId = request.ModelId,
            UseDraft = request.UseDraft,
            IsAdmin = scope.IsAdmin,
            SubTenantId = scope.SubTenantId,
            DepartmentCodes = scope.DepartmentCodes,
            HidePii = scope.HidePii,
            Spec = new QuerySpec
            {
                Mode = QueryModes.Aggregate,
                Dimensions = [new QueryDimension { Field = request.Field }],
                Measures = [new QueryMeasure { Field = request.Field, Agg = Aggregations.Count, Key = "__count" }],
                Filters = filters,
                Sort = [new QuerySort { Field = "__count", Dir = "desc" }],
                Limit = pageSize,
                Offset = (Math.Max(request.PageNumber, 1) - 1) * pageSize,
            },
        }, ct);
        if (!result.Success)
            return BaseResult<List<FieldValueDto>>.Failure(result.Errors);

        return BaseResult<List<FieldValueDto>>.Ok(result.Data.Rows
            .Select(r => new FieldValueDto(r[0], CountOf(r[1])))
            .ToList());
    }

    private static long CountOf(object? value) => value switch
    {
        null => 0,
        JsonElement { ValueKind: JsonValueKind.Number } number => number.TryGetInt64(out var integer) ? integer : (long)number.GetDecimal(),
        JsonElement { ValueKind: JsonValueKind.String } text when long.TryParse(text.GetString(), out var parsed) => parsed,
        JsonElement => 0,
        IConvertible convertible => Convert.ToInt64(convertible, CultureInfo.InvariantCulture),
        _ => 0,
    };
}

public sealed class AdminQueryHandler(IModelQueryService queryService) : IRequestHandler<AdminQueryCommand, BaseResult<TabularResult>>
{
    public Task<BaseResult<TabularResult>> Handle(AdminQueryCommand request, CancellationToken ct)
        => queryService.ExecuteAsync(new ModelQueryRequest
        {
            ModelId = request.ModelId,
            UseDraft = request.UseDraft,
            IsAdmin = true,
            Spec = request.Spec,
        }, ct);
}

internal static class MetricRules
{
    public static MetricDto ToDto(Metric m) => new()
    {
        Id = m.Id,
        ModelId = m.ModelId,
        Code = m.Code,
        Label = m.Label,
        Expression = m.Expression,
        Format = m.Format,
        Description = m.Description,
        Status = m.Status,
    };
}

internal static class ExpressionValidator
{
    private const string ProbeKey = "dd_expression_probe";

    public static async Task<ExpressionValidationDto> ValidateAsync(IApplicationUnitOfWork uow, ITenantContext tenantContext,
        Guid modelId, string? expression, string context, int? stepIndex, CancellationToken ct)
    {
        try
        {
            ExpressionParser.Parse(expression);
        }
        catch (ExpressionException ex)
        {
            return Invalid(ex);
        }

        var model = await uow.Repository<DataModel>().GetQueryable(x => x.Id == modelId && !x.IsDeleted).FirstAsync(ct);
        var draft = DataModelDefinition.Parse(model.DraftDefinitionJson);
        var ctx = ModelQueryService.CreateContext(tenantContext.TenantId!);

        try
        {
            if (context == "row")
            {
                var steps = draft.Steps.ToList();
                var insertAt = Math.Clamp(stepIndex ?? steps.Count, 0, steps.Count);
                steps = steps.Take(insertAt).ToList();
                steps.Add(new ModelStep { Type = "calc", Key = ProbeKey, Expr = expression });
                var probe = draft with
                {
                    Steps = steps,
                    Output = [new ModelOutputField { Key = ProbeKey, Role = FieldRoles.Attribute }],
                };
                var input = await ModelInputLoader.LoadAsync(uow, modelId, probe, null, ct);
                var meta = ModelBaseBuilder.Build(input, ctx, new SqlParameterBag());
                return new ExpressionValidationDto { Valid = true, DataType = ExprTypes.ToDataType(meta.Columns[ProbeKey].Type) };
            }

            var aggregateInput = await ModelInputLoader.LoadAsync(uow, modelId, draft, null, ct);
            aggregateInput = aggregateInput with
            {
                Metrics = [new MetricInfo { Code = ProbeKey, Label = ProbeKey, Expression = expression! }],
            };
            var compiled = ModelQueryCompiler.Compile(aggregateInput,
                new QuerySpec { Measures = [new QueryMeasure { Metric = ProbeKey }] }, ctx);
            return new ExpressionValidationDto { Valid = true, DataType = compiled.Columns[0].Type };
        }
        catch (QueryCompileException ex)
        {
            var message = Regex.Replace(ex.Message, @"^(steps\[\d+\]\.expr \(dd_expression_probe\): |Chỉ số 'dd_expression_probe': )", "");
            return new ExpressionValidationDto { Valid = false, Error = message };
        }
    }

    private static ExpressionValidationDto Invalid(ExpressionException ex) => new()
    {
        Valid = false,
        Error = ex.Message,
        Line = ex.Line,
        Column = ex.Column,
    };
}
