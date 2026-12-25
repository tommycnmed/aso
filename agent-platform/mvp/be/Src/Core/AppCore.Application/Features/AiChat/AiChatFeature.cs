using AppCore.Application.Features.Agents;
using AppCore.Application.Features.Reports;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.Ai;
using AppCore.Domain.Entities.Reports;
using AppCore.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.AiChat;

public record AiChatMessageDto
{
    public Guid Id { get; init; }

    public string Role { get; init; } = null!;

    public string Content { get; init; } = null!;

    public DateTimeOffset? SnapshotAtUtc { get; init; }

    public string? Model { get; init; }

    public string? ProviderCode { get; init; }

    public Guid? ReportId { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}

public record AiChatThreadDto
{
    public Guid? ThreadId { get; init; }

    public string ContextType { get; init; } = null!;

    public string ContextKey { get; init; } = null!;

    public Guid? SubTenantId { get; init; }
    public string? DepartmentCode { get; init; }
    public DateTimeOffset? LastMessageAtUtc { get; init; }
    public List<AiChatMessageDto> Messages { get; init; } = [];
}

public record AiChatSendResultDto
{
    public Guid ThreadId { get; init; }
    public AiChatMessageDto UserMessage { get; init; } = null!;
    public AiChatMessageDto AssistantMessage { get; init; } = null!;
}

public record AiChatSessionDto
{
    public Guid ThreadId { get; init; }

    public string? Title { get; init; }

    public string ContextType { get; init; } = null!;
    public string ContextKey { get; init; } = null!;
    public Guid? SubTenantId { get; init; }
    public string? DepartmentCode { get; init; }
    public DateTimeOffset? LastMessageAtUtc { get; init; }
    public int MessageCount { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public record AiWidgetCommentaryDto
{
    public string WidgetKey { get; init; } = null!;
    public Guid? SubTenantId { get; init; }
    public string? DepartmentCode { get; init; }
    public string PeriodType { get; init; } = null!;
    public string Commentary { get; init; } = null!;
    public string? Model { get; init; }
    public DateTimeOffset? SnapshotAtUtc { get; init; }
    public DateTimeOffset GeneratedAtUtc { get; init; }
}

public record GetAiChatThreadQuery : IRequest<BaseResult<AiChatThreadDto>>
{
    public string ContextType { get; set; } = AiChatConstants.ContextTypes.Widget;

    public string ContextKey { get; set; } = null!;

    public Guid? ThreadId { get; set; }

    public Guid? SubTenantId { get; set; }
    public string? DepartmentCode { get; set; }
}

public record GetAiChatSessionsQuery : IRequest<BaseResult<List<AiChatSessionDto>>>
{
    public string ContextType { get; set; } = AiChatConstants.ContextTypes.Dashboard;
}

public record DeleteAiChatSessionCommand : IRequest<BaseResult<bool>>
{
    public Guid ThreadId { get; set; }
}

public record SendAiChatMessageCommand : IRequest<BaseResult<AiChatSendResultDto>>
{
    public string ContextType { get; set; } = AiChatConstants.ContextTypes.Widget;
    public string ContextKey { get; set; } = null!;

    public Guid? ThreadId { get; set; }

    public string? Period { get; set; }
    public Guid? SubTenantId { get; set; }
    public string? DepartmentCode { get; set; }

    public string? Snapshot { get; set; }

    public string Message { get; set; } = null!;
}

public record GetAiWidgetCommentaryQuery : IRequest<BaseResult<AiWidgetCommentaryDto?>>
{
    public string WidgetKey { get; set; } = null!;
    public string? Period { get; set; }
    public Guid? SubTenantId { get; set; }
    public string? DepartmentCode { get; set; }
}

internal record AiChatScope(
    Guid UserId,
    Guid? SubTenantId,
    string? DepartmentCode,
    string? ProfileDepartmentCode,
    string? UserFullName);

internal static class AiChatScopeResolver
{
    internal static async Task<BaseResult<AiChatScope>> ResolveAsync(
        IUserService userService,
        IAuthenticatedUserService authenticatedUser,
        Guid? requestedSubTenantId,
        string? requestedDepartmentCode)
    {
        var roles = await authenticatedUser.GetUserRoles();
        var isAdmin = roles.Contains(SystemRoleTypes.Tenant.Admin, StringComparer.OrdinalIgnoreCase);

        var meResult = await userService.GetCurrentUserAsync();
        var me = meResult.Success ? meResult.Data : null;
        var userId = me?.Id
                     ?? (Guid.TryParse(authenticatedUser.UserId, out var sub) ? sub : Guid.Empty);

        if (isAdmin)
            return BaseResult<AiChatScope>.Ok(new AiChatScope(userId, requestedSubTenantId, requestedDepartmentCode, me?.DepartmentCode, DisplayName(me?.FullName, authenticatedUser.UserName)));

        var subTenantId = me?.SubTenantId ?? requestedSubTenantId;
        return BaseResult<AiChatScope>.Ok(new AiChatScope(userId, subTenantId, me?.DepartmentCode, me?.DepartmentCode, DisplayName(me?.FullName, authenticatedUser.UserName)));
    }

    private static string? DisplayName(string? fullName, string? userName)
        => !string.IsNullOrWhiteSpace(fullName) ? fullName : (string.IsNullOrWhiteSpace(userName) ? null : userName);

    internal static string NormalizeContextType(string? contextType)
        => string.Equals(contextType, AiChatConstants.ContextTypes.Dashboard, StringComparison.OrdinalIgnoreCase)
            ? AiChatConstants.ContextTypes.Dashboard
            : AiChatConstants.ContextTypes.Widget;
}

internal static class AiChatThreadLookup
{
    internal static async Task<AiChatThread?> FindAsync(
        IApplicationUnitOfWork uow, AiChatScope scope, string contextType, string contextKey, CancellationToken ct)
    {
        var threads = await uow.Repository<AiChatThread>().GetAllAsync(
            x => !x.IsDeleted
                 && x.UserId == scope.UserId
                 && x.ContextType == contextType
                 && x.ContextKey == contextKey
                 && x.SubTenantId == scope.SubTenantId
                 && x.DepartmentCode == scope.DepartmentCode, ct);

        return threads
            .OrderByDescending(x => x.LastMessageAtUtc ?? x.Created)
            .FirstOrDefault();
    }

    internal static async Task<AiChatThread?> FindByIdAsync(IApplicationUnitOfWork uow, AiChatScope scope, Guid threadId)
    {
        var thread = await uow.Repository<AiChatThread>().GetByIdAsync(threadId);
        return thread is null || thread.IsDeleted || thread.UserId != scope.UserId ? null : thread;
    }

    internal static string TitleFromMessage(string message, int max = 80)
    {
        var single = string.Join(' ', message.Split(default(string[]), StringSplitOptions.RemoveEmptyEntries));
        return single.Length <= max ? single : single[..(max - 1)] + "…";
    }

    internal static AiChatSessionDto ToSessionDto(AiChatThread thread, int messageCount) => new()
    {
        ThreadId = thread.Id,
        Title = thread.Title,
        ContextType = thread.ContextType,
        ContextKey = thread.ContextKey,
        SubTenantId = thread.SubTenantId,
        DepartmentCode = thread.DepartmentCode,
        LastMessageAtUtc = thread.LastMessageAtUtc,
        MessageCount = messageCount,
        CreatedAt = thread.Created,
    };

    internal static AiChatMessageDto ToDto(AiChatMessage message) => new()
    {
        Id = message.Id,
        Role = message.Role,
        Content = message.Content,
        SnapshotAtUtc = message.SnapshotAtUtc,
        Model = message.Model,
        ProviderCode = message.ProviderCode,
        ReportId = message.ReportId,
        CreatedAt = message.Created,
    };
}

internal static class AiPromptBuilder
{
    private const string FilterPeriod = "filter";

    internal static string BuildSystemPrompt(string contextType, string contextKey, string? departmentCode, string? period,
        string? snapshotJson = null)
    {
        var title = SnapshotTitle(snapshotJson);
        var isDashboard = string.Equals(contextType, AiChatConstants.ContextTypes.Dashboard, StringComparison.OrdinalIgnoreCase);
        var contextLabel = isDashboard
            ? (title is null ? "toàn bộ dashboard điều hành" : $"toàn bộ dashboard \"{title}\"")
            : $"widget \"{title ?? contextKey}\" trên dashboard";

        var scopeParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(departmentCode)) scopeParts.Add($"phòng ban {departmentCode}");
        scopeParts.Add(string.IsNullOrWhiteSpace(period) ? "kỳ hiện tại"
            : period == FilterPeriod ? "theo bộ lọc đang chọn (scope.filters trong snapshot)"
            : $"kỳ {period}");

        var structure = isDashboard
            ? "Snapshot dashboard: data.widgets là danh sách widget (title, widgetType, data); data của mỗi widget gồm columns (nhãn, kiểu, định dạng) và rows (mỗi dòng là object {nhãn cột: giá trị})."
            : "Snapshot widget: data.columns mô tả cột (nhãn, kiểu, định dạng), data.rows là các dòng {nhãn cột: giá trị}, data.previousPeriod (nếu có) là số liệu kỳ trước để so sánh.";

        return $"""
            Bạn là trợ lý phân tích dữ liệu của doanh nghiệp trong ứng dụng web.
            Người dùng đang xem {contextLabel} ({string.Join(", ", scopeParts)}).
            Toàn bộ số liệu nguồn nằm trong JSON snapshot đính kèm tin nhắn system này và lịch sử hội thoại.
            {structure}
            Khi nêu số liệu, ghi rõ lấy từ widget / cột nào. data.truncated = true nghĩa là chỉ có một phần dòng (totalRows là tổng số dòng).
            Trả lời bằng tiếng Việt, ngắn gọn, chỉ dựa trên snapshot và lịch sử; KHÔNG bịa số liệu ngoài dữ liệu.
            Bắt buộc trình bày theo cấu trúc:
            - Phát hiện: ...
            - Nguyên nhân dự kiến: ...
            - Mức ảnh hưởng: ...
            - Dữ liệu dẫn chứng: ...
            - Đề xuất: ...
            Nếu chưa đủ dữ liệu để trả lời, nói rõ là chưa đủ dữ liệu và đề xuất thông tin cần bổ sung.
            """;
    }

    private static string? SnapshotTitle(string? snapshotJson)
    {
        if (string.IsNullOrWhiteSpace(snapshotJson))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(snapshotJson);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                   && doc.RootElement.TryGetProperty("title", out var title)
                   && title.ValueKind == JsonValueKind.String
                   && !string.IsNullOrWhiteSpace(title.GetString())
                ? title.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public class GetAiChatThreadHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetAiChatThreadQuery, BaseResult<AiChatThreadDto>>
{
    public async Task<BaseResult<AiChatThreadDto>> Handle(GetAiChatThreadQuery request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ContextKey))
            return BaseResult<AiChatThreadDto>.Failure(new Error(ErrorCode.BadRequest, "Thiếu contextKey của widget."));

        var scopeResult = await AiChatScopeResolver.ResolveAsync(
            userService, authenticatedUser, request.SubTenantId, request.DepartmentCode);
        if (!scopeResult.Success || scopeResult.Data is null)
            return BaseResult<AiChatThreadDto>.Failure(
                scopeResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.BadRequest, "Không xác định được phạm vi dữ liệu."));
        var scope = scopeResult.Data;

        var contextType = AiChatScopeResolver.NormalizeContextType(request.ContextType);
        var contextKey = request.ContextKey.Trim();

        AiChatThread? thread;
        if (request.ThreadId.HasValue)
        {
            thread = await AiChatThreadLookup.FindByIdAsync(uow, scope, request.ThreadId.Value);
            if (thread is null)
                return BaseResult<AiChatThreadDto>.Failure(
                    new Error(ErrorCode.NotFound, "Không tìm thấy cuộc trò chuyện."));
        }
        else
        {
            thread = await AiChatThreadLookup.FindAsync(uow, scope, contextType, contextKey, ct);
        }

        if (thread is null)
            return BaseResult<AiChatThreadDto>.Ok(new AiChatThreadDto
            {
                ContextType = contextType,
                ContextKey = contextKey,
                SubTenantId = scope.SubTenantId,
                DepartmentCode = scope.DepartmentCode,
                Messages = [],
            });

        var messages = await uow.Repository<AiChatMessage>().GetAllAsync(
            x => !x.IsDeleted && x.ThreadId == thread.Id, ct);

        return BaseResult<AiChatThreadDto>.Ok(new AiChatThreadDto
        {
            ThreadId = thread.Id,
            ContextType = thread.ContextType,
            ContextKey = thread.ContextKey,
            SubTenantId = thread.SubTenantId,
            DepartmentCode = thread.DepartmentCode,
            LastMessageAtUtc = thread.LastMessageAtUtc,
            Messages = messages
                .OrderBy(x => x.Created)
                .Select(AiChatThreadLookup.ToDto)
                .ToList(),
        });
    }
}

public class SendAiChatMessageHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    IAiCredentialProtector protector,
    IAiChatCompletionService ai,
    IAuditLogService audit,
    ITenantContext tenantContext)
    : IRequestHandler<SendAiChatMessageCommand, BaseResult<AiChatSendResultDto>>
{
    private const int MaxHistoryMessages = 20;

    private const int MaxSnapshotLength = 512_000;

    public async Task<BaseResult<AiChatSendResultDto>> Handle(SendAiChatMessageCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BaseResult<AiChatSendResultDto>.Failure(new Error(ErrorCode.BadRequest, "Câu hỏi không được để trống."));

        if (string.IsNullOrWhiteSpace(request.ContextKey))
            return BaseResult<AiChatSendResultDto>.Failure(new Error(ErrorCode.BadRequest, "Thiếu contextKey của widget."));

        if (request.Snapshot is { Length: > MaxSnapshotLength })
            return BaseResult<AiChatSendResultDto>.Failure(new Error(ErrorCode.BadRequest, "Dữ liệu snapshot vượt quá giới hạn cho phép."));

        var scopeResult = await AiChatScopeResolver.ResolveAsync(
            userService, authenticatedUser, request.SubTenantId, request.DepartmentCode);
        if (!scopeResult.Success || scopeResult.Data is null)
            return BaseResult<AiChatSendResultDto>.Failure(
                scopeResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.BadRequest, "Không xác định được phạm vi dữ liệu."));
        var scope = scopeResult.Data;

        var resolvedProvider = await AiConfigResolver.ResolveAsync(
            uow, protector, scope.SubTenantId, scope.DepartmentCode, ct);

        var contextType = AiChatScopeResolver.NormalizeContextType(request.ContextType);
        var contextKey = request.ContextKey.Trim();

        var threadRepo = uow.Repository<AiChatThread>();
        var messageRepo = uow.Repository<AiChatMessage>();

        AiChatThread? thread;
        if (request.ThreadId.HasValue)
        {
            thread = await AiChatThreadLookup.FindByIdAsync(uow, scope, request.ThreadId.Value);
            if (thread is null)
                return BaseResult<AiChatSendResultDto>.Failure(
                    new Error(ErrorCode.NotFound, "Không tìm thấy cuộc trò chuyện."));
        }
        else if (contextType == AiChatConstants.ContextTypes.Dashboard)
        {
            thread = null;
        }
        else
        {
            thread = await AiChatThreadLookup.FindAsync(uow, scope, contextType, contextKey, ct);
        }

        var isNewThread = thread is null;
        thread ??= new AiChatThread
        {
            Id = Guid.NewGuid(),
            UserId = scope.UserId,
            ContextType = contextType,
            ContextKey = contextKey,
            SubTenantId = scope.SubTenantId,
            DepartmentCode = scope.DepartmentCode,
        };

        var existing = await messageRepo.GetAllAsync(x => !x.IsDeleted && x.ThreadId == thread.Id, ct);
        var history = existing
            .OrderByDescending(x => x.Created)
            .Take(MaxHistoryMessages)
            .OrderBy(x => x.Created)
            .ToList();

        var now = DateTimeOffset.UtcNow;
        var userMessage = new AiChatMessage
        {
            Id = Guid.NewGuid(),
            ThreadId = thread.Id,
            Role = AiChatConstants.MessageRoles.User,
            Content = request.Message.Trim(),
            SnapshotJson = string.IsNullOrWhiteSpace(request.Snapshot) ? null : request.Snapshot,
            SnapshotAtUtc = now,
        };

        await messageRepo.AddAsync(userMessage, ct);
        thread.LastMessageAtUtc = now;
        if (string.IsNullOrWhiteSpace(thread.Title))
            thread.Title = AiChatThreadLookup.TitleFromMessage(userMessage.Content);
        if (isNewThread)
            await threadRepo.AddAsync(thread, ct);
        else
            await threadRepo.UpdateAsync(thread, ct);
        await uow.SaveChangesAsync();

        var completion = await ai.CompleteAsync(new AiChatCompletionRequest
        {
            SystemPrompt = AiPromptBuilder.BuildSystemPrompt(contextType, contextKey, scope.DepartmentCode, request.Period, userMessage.SnapshotJson),
            ContextJson = userMessage.SnapshotJson ?? "{}",
            History = history.Select(x => new AiChatCompletionMessage(x.Role, x.Content)).ToList(),
            Question = userMessage.Content,
            SessionId = $"chat-{thread.Id:N}",
            Provider = resolvedProvider is null
                ? null
                : new AiChatProviderOptions
                {
                    ProviderCode = resolvedProvider.ProviderCode,
                    Protocol = resolvedProvider.Protocol,
                    BaseUrl = resolvedProvider.BaseUrl,
                    ApiKey = resolvedProvider.ApiKey,
                    Model = resolvedProvider.Model,
                },
        }, ct);

        var createdReport = contextType == AiChatConstants.ContextTypes.Dashboard
                            && ReportAiFactory.IsReportRequest(userMessage.Content)
            ? await CreateReportFromChatAsync(uow, scope, request, userMessage, completion.Content, ct)
            : null;

        var assistantContent = completion.Content;
        if (createdReport is not null)
        {
            var departmentLabel = DepartmentEnums.GetLabel(createdReport.DepartmentCode) ?? createdReport.DepartmentCode;
            assistantContent = $"{assistantContent.TrimEnd()}\n\n📄 Đã tạo báo cáo \"{createdReport.Title}\" và lưu vào mục Báo cáo — phòng ban {departmentLabel}.";
        }

        var assistantMessage = new AiChatMessage
        {
            Id = Guid.NewGuid(),
            ThreadId = thread.Id,
            Role = AiChatConstants.MessageRoles.Assistant,
            Content = assistantContent,
            SnapshotJson = userMessage.SnapshotJson,
            SnapshotAtUtc = now,
            Model = completion.Model,
            ProviderCode = completion.ProviderCode,
            ReportId = createdReport?.Id,
            PromptTokens = completion.PromptTokens,
            CompletionTokens = completion.CompletionTokens,
        };

        await messageRepo.AddAsync(assistantMessage, ct);
        thread.LastMessageAtUtc = DateTimeOffset.UtcNow;
        await threadRepo.UpdateAsync(thread, ct);
        await uow.SaveChangesAsync();

        if (createdReport is not null)
        {
            try
            {
                await audit.WriteAsync(
                    "report.created",
                    "reports",
                    createdReport.Id.ToString(),
                    "tenant",
                    tenantContext.TenantId,
                    input: new Dictionary<string, object?>
                    {
                        ["title"] = createdReport.Title,
                        ["departmentCode"] = createdReport.DepartmentCode,
                        ["source"] = ReportConstants.Sources.Ai,
                        ["via"] = "ai_chat",
                        ["period"] = createdReport.Period,
                        ["version"] = createdReport.Version,
                        ["blocks"] = ReportAudit.BlockCount(createdReport.ContentJson),
                        ["request"] = AiChatThreadLookup.TitleFromMessage(userMessage.Content, 200),
                    });
            }
            catch (Exception)
            {
            }
        }

        return BaseResult<AiChatSendResultDto>.Ok(new AiChatSendResultDto
        {
            ThreadId = thread.Id,
            UserMessage = AiChatThreadLookup.ToDto(userMessage),
            AssistantMessage = AiChatThreadLookup.ToDto(assistantMessage),
        });
    }

    private static async Task<Report?> CreateReportFromChatAsync(
        IApplicationUnitOfWork uow,
        AiChatScope scope,
        SendAiChatMessageCommand request,
        AiChatMessage userMessage,
        string assistantContent,
        CancellationToken ct)
    {
        try
        {
            var departmentCode = ReportAiFactory.ResolveDepartmentCode(scope.DepartmentCode, scope.ProfileDepartmentCode);
            var report = new Report
            {
                Id = Guid.NewGuid(),
                SubTenantId = scope.SubTenantId,
                DepartmentCode = departmentCode,
                Title = ReportAiFactory.BuildTitle(userMessage.Content),
                Description = "Báo cáo do trợ lý AI tạo từ dashboard theo yêu cầu người dùng.",
                Period = ReportConstants.Periods.Normalize(request.Period),
                Status = ReportConstants.Statuses.Draft,
                Source = ReportConstants.Sources.Ai,
                ContentJson = ReportAiFactory.BuildContentJson(userMessage.SnapshotJson, assistantContent),
                Version = 1,
                CreatedByName = scope.UserFullName,
            };

            await uow.Repository<Report>().AddAsync(report, ct);
            return report;
        }
        catch (Exception)
        {
            return null;
        }
    }
}

public class GetAiWidgetCommentaryHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetAiWidgetCommentaryQuery, BaseResult<AiWidgetCommentaryDto?>>
{
    public async Task<BaseResult<AiWidgetCommentaryDto?>> Handle(GetAiWidgetCommentaryQuery request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.WidgetKey))
            return BaseResult<AiWidgetCommentaryDto?>.Failure(new Error(ErrorCode.BadRequest, "Thiếu widgetKey."));

        var scopeResult = await AiChatScopeResolver.ResolveAsync(
            userService, authenticatedUser, request.SubTenantId, request.DepartmentCode);
        if (!scopeResult.Success || scopeResult.Data is null)
            return BaseResult<AiWidgetCommentaryDto?>.Failure(
                scopeResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.BadRequest, "Không xác định được phạm vi dữ liệu."));
        var scope = scopeResult.Data;

        var widgetKey = request.WidgetKey.Trim();
        var period = string.IsNullOrWhiteSpace(request.Period) ? "30d" : request.Period.Trim();

        var items = await uow.Repository<AiWidgetCommentary>().GetAllAsync(
            x => !x.IsDeleted
                 && x.WidgetKey == widgetKey
                 && x.PeriodType == period
                 && x.SubTenantId == scope.SubTenantId
                 && x.DepartmentCode == scope.DepartmentCode, ct);

        var latest = items.OrderByDescending(x => x.GeneratedAtUtc).FirstOrDefault();
        return BaseResult<AiWidgetCommentaryDto?>.Ok(latest is null
            ? null
            : new AiWidgetCommentaryDto
            {
                WidgetKey = latest.WidgetKey,
                SubTenantId = latest.SubTenantId,
                DepartmentCode = latest.DepartmentCode,
                PeriodType = latest.PeriodType,
                Commentary = latest.Commentary,
                Model = latest.Model,
                SnapshotAtUtc = latest.SnapshotAtUtc,
                GeneratedAtUtc = latest.GeneratedAtUtc,
            });
    }
}

public class GetAiChatSessionsHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetAiChatSessionsQuery, BaseResult<List<AiChatSessionDto>>>
{
    private const int MaxSessions = 50;

    public async Task<BaseResult<List<AiChatSessionDto>>> Handle(GetAiChatSessionsQuery request, CancellationToken ct)
    {
        var scopeResult = await AiChatScopeResolver.ResolveAsync(userService, authenticatedUser, null, null);
        if (!scopeResult.Success || scopeResult.Data is null)
            return BaseResult<List<AiChatSessionDto>>.Failure(
                scopeResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.BadRequest, "Không xác định được phạm vi dữ liệu."));
        var scope = scopeResult.Data;

        var contextType = AiChatScopeResolver.NormalizeContextType(request.ContextType);
        var threads = await uow.Repository<AiChatThread>().GetAllAsync(
            x => !x.IsDeleted && x.UserId == scope.UserId && x.ContextType == contextType, ct);

        var ordered = threads
            .OrderByDescending(x => x.LastMessageAtUtc ?? x.Created)
            .Take(MaxSessions)
            .ToList();

        if (ordered.Count == 0)
            return BaseResult<List<AiChatSessionDto>>.Ok([]);

        var threadIds = ordered.Select(x => x.Id).ToList();
        var messages = await uow.Repository<AiChatMessage>().GetAllAsync(
            x => !x.IsDeleted && threadIds.Contains(x.ThreadId), ct);
        var counts = messages
            .GroupBy(x => x.ThreadId)
            .ToDictionary(g => g.Key, g => g.Count());

        return BaseResult<List<AiChatSessionDto>>.Ok(
            ordered.Select(x => AiChatThreadLookup.ToSessionDto(x, counts.GetValueOrDefault(x.Id))).ToList());
    }
}

public class DeleteAiChatSessionHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<DeleteAiChatSessionCommand, BaseResult<bool>>
{
    public async Task<BaseResult<bool>> Handle(DeleteAiChatSessionCommand request, CancellationToken ct)
    {
        if (request.ThreadId == Guid.Empty)
            return BaseResult<bool>.Failure(new Error(ErrorCode.BadRequest, "Thiếu threadId của cuộc trò chuyện."));

        var scopeResult = await AiChatScopeResolver.ResolveAsync(userService, authenticatedUser, null, null);
        if (!scopeResult.Success || scopeResult.Data is null)
            return BaseResult<bool>.Failure(
                scopeResult.Errors?.FirstOrDefault() ?? new Error(ErrorCode.BadRequest, "Không xác định được phạm vi dữ liệu."));
        var scope = scopeResult.Data;

        var thread = await AiChatThreadLookup.FindByIdAsync(uow, scope, request.ThreadId);
        if (thread is null)
            return BaseResult<bool>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy cuộc trò chuyện."));

        var username = authenticatedUser.UserName;
        var messages = await uow.Repository<AiChatMessage>().GetAllAsync(
            x => !x.IsDeleted && x.ThreadId == thread.Id, ct);
        if (messages.Count > 0)
            await uow.Repository<AiChatMessage>().SoftDeleteRangeAsync(messages, username, ct);
        await uow.Repository<AiChatThread>().SoftDeleteAsync(thread, username, ct);
        await uow.SaveChangesAsync();

        return BaseResult<bool>.Ok(true);
    }
}
