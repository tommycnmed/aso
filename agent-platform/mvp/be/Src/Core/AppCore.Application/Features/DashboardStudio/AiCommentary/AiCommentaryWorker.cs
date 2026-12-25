using AppCore.Application.Features.Agents;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.Ai;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static AppCore.Domain.Constants.AiCommentaryConstants;

namespace AppCore.Application.Features.DashboardStudio.AiCommentary;

public sealed record AiCommentaryPlanResult(int WidgetsScanned, int TasksCreated, string? Message);

public sealed record CommentaryGenerationInput
{
    public Guid? WidgetId { get; init; }
    public string WidgetName { get; init; } = null!;
    public string WidgetType { get; init; } = null!;
    public string? Description { get; init; }
    public Guid ModelId { get; init; }
    public QuerySpec Spec { get; init; } = new();
    public AiCommentaryConfig Config { get; init; } = new();
    public CommentaryTarget Target { get; init; } = null!;
    public CommentaryPeriod Period { get; init; } = null!;
    public string? SessionId { get; init; }
}

public sealed record CommentaryGenerationOutput
{
    public AiCommentaryContent? Content { get; init; }
    public string Markdown { get; init; } = null!;
    public string? OutputProblem { get; init; }
    public string CurrentJson { get; init; } = null!;
    public string HistoryJson { get; init; } = null!;
    public int? ModelVersion { get; init; }
    public Guid ConnectionId { get; init; }
    public string ConnectionLabel { get; init; } = null!;
    public string ProviderCode { get; init; } = null!;
    public string Model { get; init; } = null!;
    public int? PromptTokens { get; init; }
    public int? CompletionTokens { get; init; }
}

public sealed class AiCommentaryException(string code, string message, bool retryable, string? status = null) : Exception(message)
{
    public string Code { get; } = code;
    public bool Retryable { get; } = retryable;
    public string? Status { get; } = status;
}

public interface IAiCommentaryWorker
{
    Task<AiCommentaryPlanResult> PlanAsync(DateOnly today, int maxTasks, CancellationToken ct);

    Task ExecuteAsync(Guid taskId, CancellationToken ct);

    Task<CommentaryGenerationOutput> GenerateAsync(CommentaryGenerationInput input, CancellationToken ct);
}

public sealed class AiCommentaryWorker(
    IApplicationUnitOfWork uow,
    IModelQueryService queryService,
    IAiChatCompletionService completion,
    IAiCredentialProtector protector,
    ILogger<AiCommentaryWorker> logger) : IAiCommentaryWorker
{
    public const int MaxAttempts = 4;
    public const int PreviousCommentaries = 3;
    private const int MaxConcurrentCallsPerConnection = 2;
    private static readonly TimeSpan BaseBackoff = TimeSpan.FromMinutes(15);
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> ConnectionGates = new();

    public static DateOnly TodayVn(DateTimeOffset? now = null) => RelativeDateRanges.TodayIn(ModelQueryService.DefaultTimeZone, now);

    public async Task<AiCommentaryPlanResult> PlanAsync(DateOnly today, int maxTasks, CancellationToken ct)
    {
        var widgets = await EnabledWidgetsAsync(ct);
        if (widgets.Count == 0)
            return new AiCommentaryPlanResult(0, 0, null);

        var index = await AiCommentaryTargetIndex.BuildAsync(uow, ct);
        var taskRepo = uow.Repository<AiCommentaryTask>();
        var now = DateTimeOffset.UtcNow;
        var created = 0;
        var notes = new List<string>();

        foreach (var (widget, config) in widgets)
        {
            if (!AiCommentaryPeriods.IsDue(config.Frequency, today))
                continue;
            var targets = index.For(widget, config);
            if (targets.Count == 0)
            {
                notes.Add($"{widget.Code}: chưa nằm trong dashboard đã xuất bản của ứng dụng nào và chưa chọn phòng ban.");
                continue;
            }

            var period = AiCommentaryPeriods.LatestCompleted(config.Frequency, today, config.EffectiveHistoryPeriods);
            var existing = await taskRepo.GetQueryable(x => x.WidgetId == widget.Id && x.Frequency == config.Frequency
                    && x.PeriodKey == period.Key && !x.IsDeleted)
                .Select(x => new { x.SubTenantId, x.DepartmentCode }).ToListAsync(ct);
            foreach (var target in targets.Where(t => !existing.Any(e => e.SubTenantId == t.SubTenantId && e.DepartmentCode == t.DepartmentCode)))
            {
                if (created >= maxTasks)
                {
                    notes.Add($"Vượt trần {maxTasks} task/ngày — các widget còn lại không được nhận xét hôm nay.");
                    return await SavePlanAsync(widgets.Count, created, notes);
                }
                await taskRepo.AddAsync(NewTask(widget.Id, config.Frequency, period, target, Triggers.Cron, now), ct);
                created++;
            }
        }
        return await SavePlanAsync(widgets.Count, created, notes);
    }

    private async Task<AiCommentaryPlanResult> SavePlanAsync(int scanned, int created, List<string> notes)
    {
        await uow.SaveChangesAsync();
        var message = notes.Count == 0 ? null : AiCommentaryPrompt.Truncate(string.Join(" ", notes), 1900);
        return new AiCommentaryPlanResult(scanned, created, message);
    }

    public static AiCommentaryTask NewTask(Guid widgetId, string frequency, CommentaryPeriod period, CommentaryTarget target, string trigger,
        DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        WidgetId = widgetId,
        SubTenantId = target.SubTenantId,
        DepartmentCode = target.DepartmentCode,
        Frequency = frequency,
        PeriodKey = period.Key,
        PeriodFrom = period.From,
        PeriodTo = period.To,
        Status = TaskStatuses.Pending,
        NextAttemptAt = now,
        Trigger = trigger,
    };

    private async Task<List<(Widget Widget, AiCommentaryConfig Config)>> EnabledWidgetsAsync(CancellationToken ct)
    {
        var widgets = await uow.Repository<Widget>()
            .GetQueryable(x => !x.IsDeleted && x.Status == StudioStatuses.Published && x.ModelId != null && x.InteractionsJson != null)
            .ToListAsync(ct);
        return widgets
            .Select(w => (Widget: w, Config: AiCommentaryConfig.FromInteractions(w.InteractionsJson)))
            .Where(x => x.Config is { Enabled: true } c && Frequencies.All.Contains(c.Frequency))
            .Select(x => (x.Widget, x.Config!))
            .ToList();
    }

    public async Task ExecuteAsync(Guid taskId, CancellationToken ct)
    {
        var taskRepo = uow.Repository<AiCommentaryTask>();
        var task = await taskRepo.GetQueryable(x => x.Id == taskId && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (task is null || task.Status != TaskStatuses.Running)
            return;

        var stopwatch = Stopwatch.StartNew();
        try
        {
            if (TodayVn() > AiCommentaryPeriods.LastRunDate(task.Frequency, task.PeriodTo))
                throw new AiCommentaryException("EXPIRED", "Quá hạn chạy của kỳ — kỳ mới đã bắt đầu.", false, TaskStatuses.Expired);

            var widget = await uow.Repository<Widget>().GetQueryable(x => x.Id == task.WidgetId && !x.IsDeleted).FirstOrDefaultAsync(ct);
            var config = AiCommentaryConfig.FromInteractions(widget?.InteractionsJson);
            if (widget?.ModelId is not { } modelId || widget.Status != StudioStatuses.Published || config is not { Enabled: true })
                throw new AiCommentaryException("CANCELLED", "Widget đã bị xoá, chưa xuất bản hoặc đã tắt nhận xét AI.", false, TaskStatuses.Cancelled);
            if (string.IsNullOrWhiteSpace(widget.QueryJson))
                throw new AiCommentaryException("CONFIG_INVALID", "Widget chưa có Query Spec.", false);

            var output = await GenerateAsync(new CommentaryGenerationInput
            {
                WidgetId = widget.Id,
                WidgetName = widget.Name,
                WidgetType = widget.WidgetType,
                Description = widget.Description,
                ModelId = modelId,
                Spec = JsonSerializer.Deserialize<QuerySpec>(widget.QueryJson, Widgets.WidgetMapper.Json)!,
                Config = config,
                Target = new CommentaryTarget(task.SubTenantId, task.DepartmentCode),
                Period = AiCommentaryPeriods.FromKey(task.Frequency, task.PeriodKey, config.EffectiveHistoryPeriods),
                SessionId = $"ai-commentary-{task.Id:N}",
            }, ct);

            var commentary = new AiWidgetCommentary
            {
                Id = Guid.NewGuid(),
                WidgetKey = WidgetKeyPrefix + widget.Id,
                WidgetId = widget.Id,
                SubTenantId = task.SubTenantId,
                DepartmentCode = task.DepartmentCode,
                PeriodType = task.Frequency,
                Frequency = task.Frequency,
                PeriodKey = task.PeriodKey,
                PeriodFrom = task.PeriodFrom,
                PeriodTo = task.PeriodTo,
                Commentary = output.Markdown,
                ContentJson = output.Content is null ? null : JsonSerializer.Serialize(output.Content, AiCommentaryPrompt.Json),
                SnapshotJson = output.CurrentJson,
                HistoryJson = output.HistoryJson,
                SnapshotAtUtc = DateTimeOffset.UtcNow,
                Model = output.Model,
                ProviderCode = output.ProviderCode,
                ConnectionId = output.ConnectionId,
                ModelVersion = output.ModelVersion,
                WidgetVersion = widget.Version,
                GeneratedAtUtc = DateTimeOffset.UtcNow,
            };
            await uow.Repository<AiWidgetCommentary>().AddAsync(commentary, ct);

            task.Status = TaskStatuses.Succeeded;
            task.CommentaryId = commentary.Id;
            task.ErrorCode = output.OutputProblem is null ? null : "OUTPUT_INVALID";
            task.ErrorMessage = output.OutputProblem;
            task.PromptTokens = output.PromptTokens;
            task.CompletionTokens = output.CompletionTokens;
        }
        catch (AiCommentaryException ex)
        {
            Fail(task, ex.Code, ex.Message, ex.Retryable, ex.Status);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Nhận xét AI task {TaskId} lỗi không mong đợi.", task.Id);
            Fail(task, "UNEXPECTED", ex.Message, retryable: true, status: null);
        }

        task.DurationMs = (int)stopwatch.ElapsedMilliseconds;
        task.LockedUntil = null;
        task.FinishedAt = DateTimeOffset.UtcNow;
        await taskRepo.UpdateAsync(task, CancellationToken.None);
        await uow.SaveChangesAsync();
    }

    private static void Fail(AiCommentaryTask task, string code, string message, bool retryable, string? status)
    {
        task.ErrorCode = code;
        task.ErrorMessage = AiCommentaryPrompt.Truncate(message, 1900);
        if (status is not null)
        {
            task.Status = status;
            return;
        }
        task.Status = TaskStatuses.Failed;
        if (!retryable)
            task.Attempts = MaxAttempts;
        else
            task.NextAttemptAt = DateTimeOffset.UtcNow + BaseBackoff * Math.Pow(2, Math.Max(0, task.Attempts - 1));
    }

    public async Task<CommentaryGenerationOutput> GenerateAsync(CommentaryGenerationInput input, CancellationToken ct)
    {
        var target = input.Target;
        var provider = await AiConfigResolver.ResolveAsync(uow, protector, target.SubTenantId, target.DepartmentCode, ct)
            ?? throw new AiCommentaryException("NO_AI_CONNECTION",
                $"Phòng ban {target.DepartmentCode} (và công ty con / tenant) chưa có Kết nối AI đang bật.", false, TaskStatuses.SkippedNoAi);

        var fields = await AiCommentaryModelFields.LoadAsync(uow, input.ModelId, ct);
        var timeField = AiCommentaryRules.ResolveTimeField(input.Config, input.Spec, fields)
            ?? throw new AiCommentaryException("CONFIG_INVALID", "Không xác định được trường thời gian của widget.", false);

        var current = await QueryAsync(input, AiCommentaryQueryBuilder.Current(input.Spec, timeField, input.Period), ct);
        if (AiCommentaryPrompt.IsEmpty(current))
            throw new AiCommentaryException("NO_DATA", $"Không có dữ liệu kỳ {input.Period.Label}.", false, TaskStatuses.SkippedNoData);
        var history = await QueryAsync(input,
            AiCommentaryQueryBuilder.History(input.Spec, timeField, input.Period, input.Config.BreakdownTop), ct);

        var currentData = AiCommentaryPrompt.CurrentData(current);
        var historyData = AiCommentaryPrompt.HistoryData(history, input.Period);
        var previous = input.WidgetId is { } widgetId ? await PreviousAsync(widgetId, input, ct) : [];
        var modelName = await uow.Repository<DataModel>().GetQueryable(x => x.Id == input.ModelId).Select(x => x.Name).FirstOrDefaultAsync(ct);
        var context = AiCommentaryPrompt.BuildContextJson(new CommentaryWidgetInfo(input.WidgetName, input.WidgetType, input.Description, modelName),
            target.SubTenantId, target.DepartmentCode, input.Period, currentData, historyData, previous, input.Config.Instruction);

        var options = new AiChatProviderOptions
        {
            ProviderCode = provider.ProviderCode,
            Protocol = provider.Protocol,
            BaseUrl = provider.BaseUrl,
            ApiKey = provider.ApiKey,
            Model = provider.Model,
            TimeoutSeconds = 90,
        };
        var request = new AiChatCompletionRequest
        {
            SystemPrompt = AiCommentaryPrompt.SystemPrompt(target.DepartmentCode, input.Period),
            ContextJson = context,
            Question = AiCommentaryPrompt.Question,
            Provider = options,
            SessionId = input.SessionId,
            ThrowOnError = true,
        };

        var result = await CallAsync(provider.ConnectionId, request, ct);
        var (content, problem) = AiCommentaryPrompt.Parse(result.Content);
        var promptTokens = result.PromptTokens;
        var completionTokens = result.CompletionTokens;
        if (content is null)
        {
            var retry = await CallAsync(provider.ConnectionId, request with
            {
                History = [new(AiChatConstants.MessageRoles.User, AiCommentaryPrompt.Question), new(AiChatConstants.MessageRoles.Assistant, result.Content)],
                Question = AiCommentaryPrompt.RetryQuestion(problem!),
            }, ct);
            promptTokens = Sum(promptTokens, retry.PromptTokens);
            completionTokens = Sum(completionTokens, retry.CompletionTokens);
            (content, var retryProblem) = AiCommentaryPrompt.Parse(retry.Content);
            if (content is null)
            {
                logger.LogWarning("AI trả nhận xét sai schema 2 lần ({Problem}) — lưu nguyên văn.", retryProblem);
                result = retry;
                problem = retryProblem;
            }
        }

        return new CommentaryGenerationOutput
        {
            Content = content,
            Markdown = content is null ? result.Content.Trim() : AiCommentaryPrompt.ToMarkdown(content),
            OutputProblem = content is null ? problem : null,
            CurrentJson = JsonSerializer.Serialize(currentData, AiCommentaryPrompt.Json),
            HistoryJson = JsonSerializer.Serialize(historyData, AiCommentaryPrompt.Json),
            ModelVersion = current.Meta.ModelVersion,
            ConnectionId = provider.ConnectionId,
            ConnectionLabel = provider.ConnectionLabel,
            ProviderCode = result.ProviderCode ?? provider.ProviderCode,
            Model = result.Model,
            PromptTokens = promptTokens,
            CompletionTokens = completionTokens,
        };
    }

    private async Task<TabularResult> QueryAsync(CommentaryGenerationInput input, QuerySpec spec, CancellationToken ct)
    {
        var result = await queryService.ExecuteAsync(new ModelQueryRequest
        {
            ModelId = input.ModelId,
            Spec = spec,
            SubTenantId = input.Target.SubTenantId?.ToString(),
            DepartmentCodes = [input.Target.DepartmentCode],
            HidePii = true,
            IsAdmin = true,
        }, ct);
        if (result.Success)
            return result.Data;
        var error = result.Errors?.FirstOrDefault();
        throw new AiCommentaryException(error?.ErrorCode.ToString() ?? "QUERY_FAILED",
            $"Truy vấn dữ liệu widget lỗi: {error?.Description}", retryable: error?.ErrorCode == ErrorCode.QueryTimeout);
    }

    private async Task<List<PreviousCommentary>> PreviousAsync(Guid widgetId, CommentaryGenerationInput input, CancellationToken ct)
    {
        var from = input.Period.From;
        var rows = await uow.Repository<AiWidgetCommentary>()
            .GetQueryable(x => x.WidgetId == widgetId && x.SubTenantId == input.Target.SubTenantId
                && x.DepartmentCode == input.Target.DepartmentCode && x.Frequency == input.Period.Frequency
                && x.PeriodFrom < from && !x.IsDeleted)
            .OrderByDescending(x => x.PeriodFrom).ThenByDescending(x => x.GeneratedAtUtc)
            .Select(x => new { x.PeriodKey, x.ContentJson, x.Commentary })
            .Take(PreviousCommentaries * 2)
            .ToListAsync(ct);
        return rows.DistinctBy(r => r.PeriodKey).Take(PreviousCommentaries)
            .Select(r => new PreviousCommentary(r.PeriodKey!, SummaryOf(r.ContentJson, r.Commentary)))
            .ToList();
    }

    public static string SummaryOf(string? contentJson, string commentary)
    {
        if (contentJson is not null)
        {
            try
            {
                if (JsonSerializer.Deserialize<AiCommentaryContent>(contentJson, AiCommentaryPrompt.Json) is { } content)
                    return AiCommentaryPrompt.Summarize(content);
            }
            catch (JsonException)
            {
            }
        }
        return AiCommentaryPrompt.Truncate(commentary, AiCommentaryPrompt.MaxPreviousSummaryLength);
    }

    private async Task<AiChatCompletionResult> CallAsync(Guid connectionId, AiChatCompletionRequest request, CancellationToken ct)
    {
        var gate = ConnectionGates.GetOrAdd(connectionId, _ => new SemaphoreSlim(MaxConcurrentCallsPerConnection));
        await gate.WaitAsync(ct);
        try
        {
            return await completion.CompleteAsync(request, ct);
        }
        catch (AiProviderCallException ex)
        {
            var auth = ex.StatusCode is 401 or 403;
            throw new AiCommentaryException(auth ? "AI_AUTH_FAILED" : "AI_CALL_FAILED", ex.Message, retryable: !auth);
        }
        finally
        {
            gate.Release();
        }
    }

    private static int? Sum(int? a, int? b) => a is null && b is null ? null : (a ?? 0) + (b ?? 0);
}
