using AppCore.Application.Features.Agents;
using AppCore.Application.Features.DashboardStudio.Viewer;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.Ai;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static AppCore.Domain.Constants.AiCommentaryConstants;

namespace AppCore.Application.Features.DashboardStudio.AiCommentary;

public sealed record AiCommentaryDto
{
    public Guid Id { get; init; }
    public Guid WidgetId { get; init; }
    public Guid? SubTenantId { get; init; }
    public string? DepartmentCode { get; init; }
    public string? DepartmentLabel { get; init; }
    public string Frequency { get; init; } = null!;
    public string PeriodKey { get; init; } = null!;
    public string PeriodLabel { get; init; } = null!;
    public DateOnly? PeriodFrom { get; init; }
    public DateOnly? PeriodTo { get; init; }
    public AiCommentaryContent? Content { get; init; }
    public string Markdown { get; init; } = null!;
    public string? ProviderCode { get; init; }
    public string? Model { get; init; }
    public string? ConnectionLabel { get; init; }
    public DateTimeOffset GeneratedAt { get; init; }
    public bool Outdated { get; init; }
}

public sealed record AiCommentaryDepartmentDto(string Code, string Label);

public sealed record ViewerAiCommentaryDto
{
    public List<AiCommentaryDepartmentDto> Departments { get; init; } = [];
    public string? Department { get; init; }
    public string? Frequency { get; init; }
    public List<AiCommentaryDto> Items { get; init; } = [];
}

public sealed record AiCommentaryTargetDto
{
    public Guid? SubTenantId { get; init; }
    public string DepartmentCode { get; init; } = null!;
    public string DepartmentLabel { get; init; } = null!;
    public bool HasAi { get; init; }
    public Guid? ConnectionId { get; init; }
    public string? ConnectionLabel { get; init; }
    public string? ProviderCode { get; init; }
    public string? Model { get; init; }
}

public sealed record AiCommentaryTargetsDto
{
    public bool Enabled { get; init; }
    public string? Frequency { get; init; }
    public string? NextPeriodLabel { get; init; }
    public List<AiCommentaryTargetDto> Targets { get; init; } = [];
    public List<string> Warnings { get; init; } = [];
}

public sealed record AiCommentaryTaskDto
{
    public Guid Id { get; init; }
    public Guid WidgetId { get; init; }
    public string? WidgetName { get; init; }
    public Guid? SubTenantId { get; init; }
    public string DepartmentCode { get; init; } = null!;
    public string? DepartmentLabel { get; init; }
    public string Frequency { get; init; } = null!;
    public string PeriodKey { get; init; } = null!;
    public string Status { get; init; } = null!;
    public int Attempts { get; init; }
    public DateTimeOffset NextAttemptAt { get; init; }
    public string Trigger { get; init; } = null!;
    public Guid? CommentaryId { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }
    public int? PromptTokens { get; init; }
    public int? CompletionTokens { get; init; }
    public int? DurationMs { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? FinishedAt { get; init; }
}

public sealed record AiCommentaryPreviewDto
{
    public string PeriodKey { get; init; } = null!;
    public string PeriodLabel { get; init; } = null!;
    public string DepartmentCode { get; init; } = null!;
    public AiCommentaryContent? Content { get; init; }
    public string Markdown { get; init; } = null!;
    public string? OutputProblem { get; init; }
    public string ProviderCode { get; init; } = null!;
    public string Model { get; init; } = null!;
    public string ConnectionLabel { get; init; } = null!;
    public int? PromptTokens { get; init; }
    public int? CompletionTokens { get; init; }
}

public sealed record GetAiCommentaryTargetsQuery(Guid WidgetId) : IRequest<BaseResult<AiCommentaryTargetsDto>>;

public sealed record PreviewAiCommentaryCommand : IRequest<BaseResult<AiCommentaryPreviewDto>>
{
    public Guid? WidgetId { get; init; }
    public string Name { get; init; } = null!;
    public string WidgetType { get; init; } = null!;
    public string? Description { get; init; }
    public Guid? ModelId { get; init; }
    public QuerySpec? Query { get; init; }
    public AiCommentaryConfig Config { get; init; } = new();
    public string DepartmentCode { get; init; } = null!;
    public Guid? SubTenantId { get; init; }
}

public sealed record RunAiCommentaryCommand(Guid WidgetId) : IRequest<BaseResult<int>>;

public sealed record GetAiCommentaryTasksQuery : IRequest<BaseResult<List<AiCommentaryTaskDto>>>
{
    public string? Status { get; init; }
    public Guid? WidgetId { get; init; }
    public DateOnly? Date { get; init; }
    public int Limit { get; init; } = 100;
}

public sealed record RetryAiCommentaryTaskCommand(Guid Id) : IRequest<BaseResult<AiCommentaryTaskDto>>;

public sealed record GetViewerAiCommentaryQuery : IRequest<BaseResult<ViewerAiCommentaryDto>>
{
    public string Slug { get; set; } = null!;
    public Guid ItemId { get; set; }
    public string? App { get; set; }
    public string? Department { get; set; }
    public int Limit { get; set; } = 10;
}

public sealed class GetAiCommentaryTargetsHandler(IApplicationUnitOfWork uow, IAiCredentialProtector protector)
    : IRequestHandler<GetAiCommentaryTargetsQuery, BaseResult<AiCommentaryTargetsDto>>
{
    public async Task<BaseResult<AiCommentaryTargetsDto>> Handle(GetAiCommentaryTargetsQuery request, CancellationToken ct)
    {
        var widget = await uow.Repository<Widget>().GetQueryable(x => x.Id == request.WidgetId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (widget is null)
            return BaseResult<AiCommentaryTargetsDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy widget."));
        var config = AiCommentaryConfig.FromInteractions(widget.InteractionsJson) ?? new AiCommentaryConfig();

        var index = await AiCommentaryTargetIndex.BuildAsync(uow, ct);
        var targets = new List<AiCommentaryTargetDto>();
        foreach (var target in index.For(widget, config))
        {
            var ai = await AiConfigResolver.ResolveAsync(uow, protector, target.SubTenantId, target.DepartmentCode, ct);
            targets.Add(new AiCommentaryTargetDto
            {
                SubTenantId = target.SubTenantId,
                DepartmentCode = target.DepartmentCode,
                DepartmentLabel = DepartmentEnums.GetLabel(target.DepartmentCode) ?? target.DepartmentCode,
                HasAi = ai is not null,
                ConnectionId = ai?.ConnectionId,
                ConnectionLabel = ai?.ConnectionLabel,
                ProviderCode = ai?.ProviderCode,
                Model = ai?.Model,
            });
        }

        var warnings = new List<string>();
        if (widget.Status != StudioStatuses.Published)
            warnings.Add("Widget chưa xuất bản — job chỉ nhận xét widget đã xuất bản.");
        if (targets.Count == 0)
            warnings.Add("Chưa có phòng ban nhận nhận xét: đưa widget vào dashboard đã xuất bản của một ứng dụng, hoặc chọn phòng ban.");
        warnings.AddRange(targets.Where(t => !t.HasAi).Select(t => $"{t.DepartmentLabel}: chưa có Kết nối AI — nhận xét sẽ bị bỏ qua."));

        return BaseResult<AiCommentaryTargetsDto>.Ok(new AiCommentaryTargetsDto
        {
            Enabled = config.Enabled,
            Frequency = config.Enabled ? config.Frequency : null,
            NextPeriodLabel = config.Enabled && Frequencies.All.Contains(config.Frequency)
                ? AiCommentaryPeriods.LatestCompleted(config.Frequency, AiCommentaryWorker.TodayVn(), config.EffectiveHistoryPeriods).Label
                : null,
            Targets = targets,
            Warnings = warnings,
        });
    }
}

public sealed class PreviewAiCommentaryHandler(IApplicationUnitOfWork uow, IAiCommentaryWorker worker)
    : IRequestHandler<PreviewAiCommentaryCommand, BaseResult<AiCommentaryPreviewDto>>
{
    public async Task<BaseResult<AiCommentaryPreviewDto>> Handle(PreviewAiCommentaryCommand request, CancellationToken ct)
    {
        var department = DepartmentEnums.Normalize(request.DepartmentCode);
        if (department is null)
            return BaseResult<AiCommentaryPreviewDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Chọn phòng ban để chạy thử.", "departmentCode"));
        var config = request.Config with { Enabled = true };
        var fields = request.ModelId is { } modelId ? await AiCommentaryModelFields.LoadAsync(uow, modelId, ct) : [];
        if (AiCommentaryRules.Validate(config, request.WidgetType, request.ModelId, request.Query, fields) is { } invalid)
            return BaseResult<AiCommentaryPreviewDto>.Failure(new Error(ErrorCode.FieldDataInvalid, invalid, "interactions.aiCommentary"));

        var period = AiCommentaryPeriods.LatestCompleted(config.Frequency, AiCommentaryWorker.TodayVn(), config.EffectiveHistoryPeriods);
        try
        {
            var output = await worker.GenerateAsync(new CommentaryGenerationInput
            {
                WidgetId = request.WidgetId,
                WidgetName = string.IsNullOrWhiteSpace(request.Name) ? "Widget" : request.Name,
                WidgetType = request.WidgetType,
                Description = request.Description,
                ModelId = request.ModelId!.Value,
                Spec = request.Query ?? new QuerySpec(),
                Config = config,
                Target = new CommentaryTarget(request.SubTenantId, department),
                Period = period,
            }, ct);
            return BaseResult<AiCommentaryPreviewDto>.Ok(new AiCommentaryPreviewDto
            {
                PeriodKey = period.Key,
                PeriodLabel = period.Label,
                DepartmentCode = department,
                Content = output.Content,
                Markdown = output.Markdown,
                OutputProblem = output.OutputProblem,
                ProviderCode = output.ProviderCode,
                Model = output.Model,
                ConnectionLabel = output.ConnectionLabel,
                PromptTokens = output.PromptTokens,
                CompletionTokens = output.CompletionTokens,
            });
        }
        catch (AiCommentaryException ex)
        {
            return BaseResult<AiCommentaryPreviewDto>.Failure(new Error(ErrorCode.BadRequest, ex.Message));
        }
    }
}

public sealed class RunAiCommentaryHandler(IApplicationUnitOfWork uow) : IRequestHandler<RunAiCommentaryCommand, BaseResult<int>>
{
    public async Task<BaseResult<int>> Handle(RunAiCommentaryCommand request, CancellationToken ct)
    {
        var widget = await uow.Repository<Widget>().GetQueryable(x => x.Id == request.WidgetId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (widget is null)
            return BaseResult<int>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy widget."));
        if (widget.Status != StudioStatuses.Published)
            return BaseResult<int>.Failure(new Error(ErrorCode.BadRequest, "Xuất bản widget trước khi chạy nhận xét AI."));
        if (AiCommentaryConfig.FromInteractions(widget.InteractionsJson) is not { Enabled: true } config)
            return BaseResult<int>.Failure(new Error(ErrorCode.BadRequest, "Widget chưa bật nhận xét AI."));

        var targets = (await AiCommentaryTargetIndex.BuildAsync(uow, ct)).For(widget, config);
        if (targets.Count == 0)
            return BaseResult<int>.Failure(new Error(ErrorCode.BadRequest, "Chưa có phòng ban nhận nhận xét."));

        var period = AiCommentaryPeriods.LatestCompleted(config.Frequency, AiCommentaryWorker.TodayVn(), config.EffectiveHistoryPeriods);
        var repo = uow.Repository<AiCommentaryTask>();
        var existing = await repo.GetQueryable(x => x.WidgetId == widget.Id && x.Frequency == config.Frequency && x.PeriodKey == period.Key
            && !x.IsDeleted, disableTracking: false).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        foreach (var target in targets)
        {
            if (existing.FirstOrDefault(e => e.SubTenantId == target.SubTenantId && e.DepartmentCode == target.DepartmentCode) is { } task)
            {
                if (task.Status == TaskStatuses.Running)
                    continue;
                AiCommentaryTaskRules.Reset(task, Triggers.Manual, now);
                await repo.UpdateAsync(task, ct);
            }
            else
            {
                await repo.AddAsync(AiCommentaryWorker.NewTask(widget.Id, config.Frequency, period, target, Triggers.Manual, now), ct);
            }
        }
        await uow.SaveChangesAsync();
        return BaseResult<int>.Ok(targets.Count);
    }
}

public sealed class GetAiCommentaryTasksHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetAiCommentaryTasksQuery, BaseResult<List<AiCommentaryTaskDto>>>
{
    public async Task<BaseResult<List<AiCommentaryTaskDto>>> Handle(GetAiCommentaryTasksQuery request, CancellationToken ct)
    {
        var query = uow.Repository<AiCommentaryTask>().GetQueryable(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(x => x.Status == request.Status);
        if (request.WidgetId is { } widgetId)
            query = query.Where(x => x.WidgetId == widgetId);
        if (request.Date is { } date)
        {
            var from = RelativeDateRanges.StartOfDayUtc(date, ModelQueryService.DefaultTimeZone);
            var to = RelativeDateRanges.StartOfDayUtc(date.AddDays(1), ModelQueryService.DefaultTimeZone);
            query = query.Where(x => x.Created >= from && x.Created < to);
        }
        var tasks = await query.OrderByDescending(x => x.Created).Take(Math.Clamp(request.Limit, 1, 500)).ToListAsync(ct);
        var names = await AiCommentaryTaskRules.WidgetNamesAsync(uow, tasks.Select(t => t.WidgetId), ct);
        return BaseResult<List<AiCommentaryTaskDto>>.Ok(tasks.Select(t => AiCommentaryTaskRules.ToDto(t, names)).ToList());
    }
}

public sealed class RetryAiCommentaryTaskHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<RetryAiCommentaryTaskCommand, BaseResult<AiCommentaryTaskDto>>
{
    public async Task<BaseResult<AiCommentaryTaskDto>> Handle(RetryAiCommentaryTaskCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<AiCommentaryTask>();
        var task = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (task is null)
            return BaseResult<AiCommentaryTaskDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy task nhận xét."));
        if (task.Status == TaskStatuses.Running)
            return BaseResult<AiCommentaryTaskDto>.Failure(new Error(ErrorCode.BadRequest, "Task đang chạy."));

        AiCommentaryTaskRules.Reset(task, Triggers.Manual, DateTimeOffset.UtcNow);
        await repo.UpdateAsync(task, ct);
        await uow.SaveChangesAsync();
        var names = await AiCommentaryTaskRules.WidgetNamesAsync(uow, [task.WidgetId], ct);
        return BaseResult<AiCommentaryTaskDto>.Ok(AiCommentaryTaskRules.ToDto(task, names));
    }
}

public sealed class GetViewerAiCommentaryHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetViewerAiCommentaryQuery, BaseResult<ViewerAiCommentaryDto>>
{
    public async Task<BaseResult<ViewerAiCommentaryDto>> Handle(GetViewerAiCommentaryQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var access = await ViewerAccess.ResolveAsync(uow, scope, request.Slug, request.App, ct);
        if (!access.Success)
            return BaseResult<ViewerAiCommentaryDto>.Failure(access.Errors);
        if (ViewerAccess.WidgetOf(access.Data, request.ItemId) is not { } target)
            return BaseResult<ViewerAiCommentaryDto>.Failure(ViewerAccess.ItemDenied());

        var widgetId = target.Widget.Id;
        var sub = scope.SubTenantId;
        var myDepartments = scope.DepartmentCodes.ToList();
        var rows = await uow.Repository<AiWidgetCommentary>()
            .GetQueryable(x => x.WidgetId == widgetId && !x.IsDeleted && (x.SubTenantId == null || x.SubTenantId == sub)
                && (scope.IsTenantAdmin || (x.DepartmentCode != null && myDepartments.Contains(x.DepartmentCode))))
            .OrderByDescending(x => x.PeriodFrom).ThenByDescending(x => x.GeneratedAtUtc)
            .Take(500)
            .ToListAsync(ct);

        var departments = rows.Select(r => r.DepartmentCode).OfType<string>().Distinct().ToList();
        var selected = request.Department is { } wanted && departments.Contains(wanted) ? wanted
            : myDepartments.FirstOrDefault(departments.Contains) ?? departments.FirstOrDefault();
        var widget = await uow.Repository<Widget>().GetQueryable(x => x.Id == widgetId).FirstOrDefaultAsync(ct);
        var frequency = AiCommentaryConfig.FromInteractions(widget?.InteractionsJson) is { Enabled: true } config ? config.Frequency : null;

        var items = rows.Where(r => r.DepartmentCode == selected && (frequency is null || r.Frequency == frequency))
            .DistinctBy(r => (r.Frequency, r.PeriodKey))
            .Take(Math.Clamp(request.Limit, 1, 50))
            .ToList();
        var labels = await AiCommentaryTaskRules.ConnectionLabelsAsync(uow, items.Select(i => i.ConnectionId), ct);

        return BaseResult<ViewerAiCommentaryDto>.Ok(new ViewerAiCommentaryDto
        {
            Departments = departments.Select(d => new AiCommentaryDepartmentDto(d, DepartmentEnums.GetLabel(d) ?? d)).ToList(),
            Department = selected,
            Frequency = frequency,
            Items = items.Select(i => AiCommentaryTaskRules.ToDto(i, widget?.Version, labels)).ToList(),
        });
    }
}

internal static class AiCommentaryTaskRules
{
    public static void Reset(AiCommentaryTask task, string trigger, DateTimeOffset now)
    {
        task.Status = TaskStatuses.Pending;
        task.Attempts = 0;
        task.NextAttemptAt = now;
        task.LockedUntil = null;
        task.Trigger = trigger;
        task.ErrorCode = null;
        task.ErrorMessage = null;
    }

    public static async Task<Dictionary<Guid, string>> WidgetNamesAsync(IApplicationUnitOfWork uow, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        return await uow.Repository<Widget>().GetQueryable(x => list.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
    }

    public static async Task<Dictionary<Guid, string>> ConnectionLabelsAsync(IApplicationUnitOfWork uow, IEnumerable<Guid?> ids, CancellationToken ct)
    {
        var list = ids.OfType<Guid>().Distinct().ToList();
        if (list.Count == 0)
            return [];
        return await uow.Repository<AiProviderConnection>().GetQueryable(x => list.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Label, ct);
    }

    public static AiCommentaryTaskDto ToDto(AiCommentaryTask t, IReadOnlyDictionary<Guid, string> widgetNames) => new()
    {
        Id = t.Id,
        WidgetId = t.WidgetId,
        WidgetName = widgetNames.GetValueOrDefault(t.WidgetId),
        SubTenantId = t.SubTenantId,
        DepartmentCode = t.DepartmentCode,
        DepartmentLabel = DepartmentEnums.GetLabel(t.DepartmentCode),
        Frequency = t.Frequency,
        PeriodKey = t.PeriodKey,
        Status = t.Status,
        Attempts = t.Attempts,
        NextAttemptAt = t.NextAttemptAt,
        Trigger = t.Trigger,
        CommentaryId = t.CommentaryId,
        ErrorCode = t.ErrorCode,
        ErrorMessage = t.ErrorMessage,
        PromptTokens = t.PromptTokens,
        CompletionTokens = t.CompletionTokens,
        DurationMs = t.DurationMs,
        CreatedAt = t.Created,
        FinishedAt = t.FinishedAt,
    };

    public static AiCommentaryDto ToDto(AiWidgetCommentary c, int? currentWidgetVersion, IReadOnlyDictionary<Guid, string> connectionLabels)
    {
        AiCommentaryContent? content = null;
        if (c.ContentJson is not null)
        {
            try
            {
                content = JsonSerializer.Deserialize<AiCommentaryContent>(c.ContentJson, AiCommentaryPrompt.Json);
            }
            catch (JsonException)
            {
            }
        }
        var frequency = c.Frequency ?? Frequencies.Daily;
        return new AiCommentaryDto
        {
            Id = c.Id,
            WidgetId = c.WidgetId ?? Guid.Empty,
            SubTenantId = c.SubTenantId,
            DepartmentCode = c.DepartmentCode,
            DepartmentLabel = DepartmentEnums.GetLabel(c.DepartmentCode),
            Frequency = frequency,
            PeriodKey = c.PeriodKey ?? "",
            PeriodLabel = c.PeriodKey is null ? "" : AiCommentaryPeriods.FromKey(frequency, c.PeriodKey, 0).Label,
            PeriodFrom = c.PeriodFrom,
            PeriodTo = c.PeriodTo,
            Content = content,
            Markdown = c.Commentary,
            ProviderCode = c.ProviderCode,
            Model = c.Model,
            ConnectionLabel = c.ConnectionId is { } id ? connectionLabels.GetValueOrDefault(id) : null,
            GeneratedAt = c.GeneratedAtUtc,
            Outdated = currentWidgetVersion is { } v && c.WidgetVersion is { } w && w < v,
        };
    }
}
