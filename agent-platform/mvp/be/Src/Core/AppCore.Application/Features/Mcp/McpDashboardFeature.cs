using AppCore.Application.Features.DashboardStudio;
using AppCore.Application.Features.DashboardStudio.Apps;
using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DashboardStudio.Widgets;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Mcp;

public sealed record McpDashboardItemSpec
{
    public string Type { get; init; } = null!;

    public string? Title { get; init; }

    public Guid? ModelId { get; init; }

    public QuerySpec? Query { get; init; }

    public string? Text { get; init; }

    public string? Width { get; init; }
}

public sealed record McpDashboardResultDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = null!;
    public string AppCode { get; init; } = null!;
    public string Title { get; init; } = null!;
    public List<string> Warnings { get; init; } = [];
}

public sealed record McpDashboardListItemDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = null!;
    public string AppCode { get; init; } = null!;
    public string Title { get; init; } = null!;
    public string Status { get; init; } = null!;
    public DateTimeOffset Created { get; init; }
}

public sealed record McpBuildDashboardCommand : IRequest<BaseResult<McpDashboardResultDto>>
{
    public string Title { get; init; } = null!;
    public string? Description { get; init; }
    public List<McpDashboardItemSpec> Items { get; init; } = [];
}

public sealed record McpListDashboardsQuery : IRequest<BaseResult<List<McpDashboardListItemDto>>>;

public static class McpDashboardRules
{
    public const int MaxItems = 12;
    public const int MaxDashboardsPerUser = 30;
    public const int MaxTitleLength = 200;
    public const int MaxInsightLength = 4000;

    public static readonly IReadOnlySet<string> ChartTypes = new HashSet<string>
    {
        WidgetTypes.Kpi, WidgetTypes.Line, WidgetTypes.Area, WidgetTypes.Bar, WidgetTypes.Pie, WidgetTypes.Table,
    };

    public const string Insight = "insight";

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static string PersonalAppCode(Guid userId) => "ai-u-" + userId.ToString("N")[..16];

    public static List<string> ValidateSpec(string? title, IReadOnlyList<McpDashboardItemSpec> items)
    {
        var issues = new List<string>();
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaxTitleLength)
            issues.Add($"title bắt buộc, tối đa {MaxTitleLength} ký tự.");
        if (items.Count == 0)
            issues.Add("Cần ít nhất một khối trong items.");
        if (items.Count > MaxItems)
            issues.Add($"Tối đa {MaxItems} khối mỗi dashboard.");

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var name = $"items[{i}]" + (string.IsNullOrWhiteSpace(item.Title) ? "" : $" '{item.Title}'");
            var type = item.Type?.Trim().ToLowerInvariant() ?? "";
            if (type == Insight)
            {
                if (string.IsNullOrWhiteSpace(item.Text))
                    issues.Add($"{name}: khối insight cần text.");
                else if (item.Text.Length > MaxInsightLength)
                    issues.Add($"{name}: text tối đa {MaxInsightLength} ký tự.");
            }
            else if (!ChartTypes.Contains(type))
                issues.Add($"{name}: type '{item.Type}' không hợp lệ (kpi, line, area, bar, pie, table, insight).");
            else
            {
                if (item.ModelId is null)
                    issues.Add($"{name}: cần modelId.");
                if (item.Query is null)
                    issues.Add($"{name}: cần query (Query Spec).");
            }
            if (item.Width is not null && WidthOf(item.Width) is null)
                issues.Add($"{name}: width chỉ nhận quarter, third, half, full.");
        }
        return issues;
    }

    private static int? WidthOf(string width) => width.Trim().ToLowerInvariant() switch
    {
        "quarter" => 6,
        "third" => 8,
        "half" => 12,
        "full" => 24,
        _ => null,
    };

    public static (int W, int H) DefaultSize(string type) => type switch
    {
        WidgetTypes.Kpi => (6, 4),
        WidgetTypes.Table => (24, 10),
        Insight => (24, 4),
        _ => (12, 8),
    };

    public static List<GridRect> Layout(IReadOnlyList<(string Type, string? Width)> items)
    {
        var rects = new List<GridRect>();
        int x = 0, y = 0, rowHeight = 0;
        foreach (var (type, width) in items)
        {
            var (defaultW, h) = DefaultSize(type);
            var w = width is not null && WidthOf(width) is { } requested ? Math.Max(requested, MinWidth(type)) : defaultW;
            if (x + w > DashboardLayoutRules.Columns)
            {
                x = 0;
                y += rowHeight;
                rowHeight = 0;
            }
            rects.Add(new GridRect { X = x, Y = y, W = w, H = h });
            x += w;
            rowHeight = Math.Max(rowHeight, h);
        }
        return rects;
    }

    private static int MinWidth(string type) => type switch
    {
        WidgetTypes.Kpi => 4,
        WidgetTypes.Table => 8,
        Insight => 2,
        _ => 6,
    };

    public static string ToSafeHtml(string text)
        => string.Concat(text.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => $"<p>{Html.Encode(p)}</p>"));

    private static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);

    public static JsonElement Visual(string type, string? title) => type switch
    {
        WidgetTypes.Kpi => JsonSerializer.SerializeToElement(new { title }, Web),
        WidgetTypes.Table => JsonSerializer.SerializeToElement(new { title }, Web),
        WidgetTypes.Pie => JsonSerializer.SerializeToElement(new { title, legend = "right", showPercent = true }, Web),
        _ => JsonSerializer.SerializeToElement(new { title, legend = "bottom" }, Web),
    };

    public static JsonElement Config(object value) => JsonSerializer.SerializeToElement(value, Web);
}

public sealed class McpBuildDashboardHandler(IUserService userService, IAuthenticatedUserService authenticatedUser,
    IApplicationUnitOfWork uow, IModelQueryService queryService)
    : IRequestHandler<McpBuildDashboardCommand, BaseResult<McpDashboardResultDto>>
{
    public async Task<BaseResult<McpDashboardResultDto>> Handle(McpBuildDashboardCommand request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        if (scope.UserId is not { } userId)
            return Fail(ErrorCode.UserNotFound, "Tài khoản chưa có hồ sơ người dùng trong tenant này.");

        var issues = McpDashboardRules.ValidateSpec(request.Title, request.Items);
        if (issues.Count > 0)
            return Fail(ErrorCode.FieldDataInvalid, string.Join(" ", issues));

        var requested = request.Items.Where(i => i.ModelId is not null).Select(i => i.ModelId!.Value).Distinct().ToList();
        var visible = await McpRules.VisibleModels(uow.Repository<DataModel>().GetQueryable(x => true), scope)
            .Where(x => requested.Contains(x.Id)).Select(x => x.Id).ToListAsync(ct);
        var problems = new List<string>();
        for (var i = 0; i < request.Items.Count; i++)
        {
            var item = request.Items[i];
            if (item.ModelId is not { } modelId)
                continue;
            var name = $"items[{i}]" + (string.IsNullOrWhiteSpace(item.Title) ? "" : $" '{item.Title}'");
            if (!visible.Contains(modelId))
            {
                problems.Add($"{name}: không tìm thấy model hoặc bạn không có quyền đọc.");
                continue;
            }
            var check = await WidgetRules.ValidateAsync(uow, queryService, item.Type.Trim().ToLowerInvariant(), modelId, item.Query, ct);
            if (!check.IsValid)
                problems.Add($"{name}: {string.Join(" ", check.Issues)}");
        }
        if (problems.Count > 0)
            return Fail(ErrorCode.FieldDataInvalid, string.Join(" ", problems));

        var dashboardRepo = uow.Repository<DynamicDashboard>();
        var appCode = McpDashboardRules.PersonalAppCode(userId);

        await using var transaction = await uow.BeginTransactionAsync();

        var app = await EnsurePersonalAppAsync(userId, appCode, ct);
        if (app is null)
            return Fail(ErrorCode.Exception, "Không tạo được không gian dashboard cá nhân.");

        var count = await dashboardRepo.GetQueryable(x => x.AppId == app.Id && !x.IsDeleted).CountAsync(ct);
        if (count >= McpDashboardRules.MaxDashboardsPerUser)
            return Fail(ErrorCode.BadRequest,
                $"Đã đạt giới hạn {McpDashboardRules.MaxDashboardsPerUser} dashboard AI. Hãy xoá bớt dashboard cũ trên website trước khi tạo mới.");

        var batch = Guid.NewGuid().ToString("N")[..10];
        var widgets = new Dictionary<int, Widget>();
        for (var i = 0; i < request.Items.Count; i++)
        {
            var item = request.Items[i];
            var type = item.Type.Trim().ToLowerInvariant();
            if (type == McpDashboardRules.Insight)
                continue;

            var created = await new CreateWidgetHandler(uow, queryService).Handle(new CreateWidgetCommand
            {
                Code = $"ai_{batch}_{i + 1}",
                Name = string.IsNullOrWhiteSpace(item.Title) ? $"{request.Title.Trim()} #{i + 1}" : item.Title.Trim(),
                Description = "Tạo bởi AI qua MCP",
                WidgetType = type,
                ModelId = item.ModelId,
                Query = item.Query,
                Visual = McpDashboardRules.Visual(type, item.Title?.Trim()),
                Tags = ["ai-generated"],
            }, ct);
            if (!created.Success)
                return Fail(ErrorCode.FieldDataInvalid, $"items[{i}]: " + Describe(created.Errors));

            var published = await new ChangeWidgetStatusHandler(uow).Handle(
                new ChangeWidgetStatusCommand { Id = created.Data.Id, Status = StudioStatuses.Published }, ct);
            if (!published.Success)
                return Fail(ErrorCode.Exception, $"items[{i}]: " + Describe(published.Errors));
            widgets[i] = await uow.Repository<Widget>().GetQueryable(x => x.Id == created.Data.Id).FirstAsync(ct);
        }

        var rects = McpDashboardRules.Layout(request.Items
            .Select(i => (i.Type.Trim().ToLowerInvariant(), i.Width)).ToList());
        var draftItems = new List<DashboardDraftItem>();
        for (var i = 0; i < request.Items.Count; i++)
        {
            var item = request.Items[i];
            var isInsight = item.Type.Trim().Equals(McpDashboardRules.Insight, StringComparison.OrdinalIgnoreCase);
            widgets.TryGetValue(i, out var widget);
            draftItems.Add(new DashboardDraftItem
            {
                Id = Guid.NewGuid(),
                Type = isInsight ? DashboardItemTypes.Element : DashboardItemTypes.Widget,
                ElementType = isInsight ? "rich_text" : null,
                Config = isInsight ? McpDashboardRules.Config(new { html = McpDashboardRules.ToSafeHtml(item.Text!) }) : null,
                WidgetId = widget?.Id,
                WidgetVersion = widget?.Version,
                Layout = new ItemLayout { Lg = rects[i] },
            });
        }
        var draft = new DashboardDraft { Items = draftItems, Settings = McpDashboardRules.Config(new { allowExport = true }) };

        var widgetTypes = widgets.Values.ToDictionary(w => w.Id, w => w.WidgetType);
        var layoutIssues = DashboardLayoutRules.Validate(draft, widgetTypes);
        if (layoutIssues.Count > 0)
            return Fail(ErrorCode.FieldDataInvalid, "Bố cục không hợp lệ: " + string.Join(" ", layoutIssues));

        var slug = "ai-" + Guid.NewGuid().ToString("N")[..12];
        var dashboard = new DynamicDashboard
        {
            Id = Guid.NewGuid(),
            AppId = app.Id,
            Code = slug,
            Name = request.Title.Trim(),
            Icon = "bar-chart",
            Description = string.IsNullOrWhiteSpace(request.Description) ? "Tạo bởi AI qua MCP" : request.Description.Trim(),
            Status = StudioStatuses.Draft,
            DraftLayoutJson = draft.ToJson(),
            SettingsJson = "{\"allowExport\":true}",
            HasUnpublishedChanges = true,
        };
        await dashboardRepo.AddAsync(dashboard, ct);
        await DashboardRules.SyncRowsAsync(uow, dashboard.Id, draft, ct);
        await uow.SaveChangesAsync();

        var publish = await new PublishDashboardHandler(uow, authenticatedUser).Handle(
            new PublishDashboardCommand { Id = dashboard.Id, ChangeNote = "Tạo bởi AI qua MCP" }, ct);
        if (!publish.Success)
            return Fail(ErrorCode.Exception, Describe(publish.Errors));

        var nodes = await MenuTree.LoadAsync(uow, app.Id, ct);
        var menu = MenuTree.Build(nodes, await MenuTree.LoadTargetsAsync(uow, nodes, ct), _ => true);
        menu.Add(new MenuNodeDto { NodeType = MenuNodeTypes.Dashboard, Title = dashboard.Name, Icon = "bar-chart", DashboardId = dashboard.Id });
        var saved = await new SaveAppMenuHandler(uow).Handle(new SaveAppMenuCommand { AppId = app.Id, Nodes = menu }, ct);
        if (!saved.Success)
            return Fail(ErrorCode.Exception, Describe(saved.Errors));

        await transaction.CommitAsync(ct);
        return BaseResult<McpDashboardResultDto>.Ok(new McpDashboardResultDto
        {
            Id = dashboard.Id,
            Slug = slug,
            AppCode = appCode,
            Title = dashboard.Name,
        });
    }

    private async Task<DashboardApp?> EnsurePersonalAppAsync(Guid userId, string appCode, CancellationToken ct)
    {
        var apps = uow.Repository<DashboardApp>();
        var app = await apps.GetQueryable(x => x.Code == appCode && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (app is null)
        {
            var me = await userService.GetCurrentUserAsync();
            var created = await new CreateAppHandler(uow).Handle(new CreateAppCommand
            {
                Code = appCode,
                Name = "Dashboard AI" + (me.Success && !string.IsNullOrWhiteSpace(me.Data.FullName) ? $" — {me.Data.FullName}" : ""),
                Icon = "robot",
                Description = "Dashboard do AI dựng qua MCP, chỉ chủ sở hữu xem được.",
                DepartmentCodes = [],
                Appearance = McpDashboardRules.Config(new { navLayout = "side" }),
                AccessMode = AppAccessModes.RolesOnly,
                Status = StudioStatuses.Published,
                SortOrder = 900,
            }, ct);
            if (!created.Success)
                return null;
            app = await apps.GetQueryable(x => x.Id == created.Data.Id).FirstAsync(ct);
        }

        var owner = await uow.Repository<AppRole>().GetQueryable(x => x.AppId == app.Id && x.Code == "owner" && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (owner is null)
            return null;
        var members = uow.Repository<AppRoleMember>();
        var subject = userId.ToString();
        if (!await members.GetQueryable(x => x.RoleId == owner.Id && x.SubjectType == "user" && x.SubjectValue == subject && !x.IsDeleted).AnyAsync(ct))
        {
            await members.AddAsync(new AppRoleMember { Id = Guid.NewGuid(), RoleId = owner.Id, SubjectType = "user", SubjectValue = subject }, ct);
            await uow.SaveChangesAsync();
        }
        return app;
    }

    private static string Describe(IEnumerable<Error>? errors)
        => errors is null ? "Lỗi không xác định." : string.Join(" ", errors.Select(e => e.Description));

    private static BaseResult<McpDashboardResultDto> Fail(ErrorCode code, string message)
        => BaseResult<McpDashboardResultDto>.Failure(new Error(code, message));
}

public sealed class McpListDashboardsHandler(IUserService userService, IAuthenticatedUserService authenticatedUser,
    IApplicationUnitOfWork uow) : IRequestHandler<McpListDashboardsQuery, BaseResult<List<McpDashboardListItemDto>>>
{
    public async Task<BaseResult<List<McpDashboardListItemDto>>> Handle(McpListDashboardsQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        if (scope.UserId is not { } userId)
            return BaseResult<List<McpDashboardListItemDto>>.Failure(new Error(ErrorCode.UserNotFound, "Tài khoản chưa có hồ sơ người dùng trong tenant này."));

        var appCode = McpDashboardRules.PersonalAppCode(userId);
        var app = await uow.Repository<DashboardApp>().GetQueryable(x => x.Code == appCode && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (app is null)
            return BaseResult<List<McpDashboardListItemDto>>.Ok([]);

        var items = await uow.Repository<DynamicDashboard>().GetQueryable(x => x.AppId == app.Id && !x.IsDeleted)
            .OrderByDescending(x => x.Created).Take(McpDashboardRules.MaxDashboardsPerUser)
            .Select(x => new McpDashboardListItemDto { Id = x.Id, Slug = x.Code, AppCode = appCode, Title = x.Name, Status = x.Status, Created = x.Created })
            .ToListAsync(ct);
        return BaseResult<List<McpDashboardListItemDto>>.Ok(items);
    }
}
