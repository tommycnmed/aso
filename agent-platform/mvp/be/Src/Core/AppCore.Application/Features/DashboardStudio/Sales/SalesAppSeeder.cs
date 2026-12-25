using AppCore.Application.Features.DataStudio.Fields;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DashboardStudio.Sales;

public sealed record SalesAppSeedResult(
    int DatasetsFound,
    int FieldsAdded,
    int ModelsCreated,
    int WidgetsCreated,
    int WidgetsSkipped,
    int DashboardsCreated,
    int DashboardsSkipped,
    bool MenuCreated,
    Guid? AppId,
    IReadOnlyList<string> Issues);

public static class SalesAppSeeder
{
    private static readonly JsonSerializerOptions ConfigJson = new(JsonSerializerDefaults.Web);

    public static Task<SalesAppSeedResult> EnsureAsync(
        IApplicationUnitOfWork uow,
        IAuthenticatedUserService user,
        IModelQueryService queryService,
        ITenantContext tenantContext,
        CancellationToken ct = default)
        => EnsureAsync(SalesAppCatalog.Definition, uow, user, queryService, tenantContext, ct);

    public static async Task<SalesAppSeedResult> EnsureAsync(
        AppCatalog catalog,
        IApplicationUnitOfWork uow,
        IAuthenticatedUserService user,
        IModelQueryService queryService,
        ITenantContext tenantContext,
        CancellationToken ct = default)
    {
        var issues = new List<string>();
        if (string.IsNullOrWhiteSpace(tenantContext.TenantId))
            return new SalesAppSeedResult(0, 0, 0, 0, 0, 0, 0, false, null,
                [$"Không xác định được tenant — không seed được ứng dụng {catalog.ShortName}."]);

        var datasetIds = await ResolveDatasetsAsync(catalog, uow, issues, ct);
        if (datasetIds.Count == 0)
            return new SalesAppSeedResult(0, 0, 0, 0, 0, 0, 0, false, null,
                [$"Chưa có dataset nào của ứng dụng {catalog.ShortName} — bỏ qua."]);
        var fieldsAdded = 0;
        foreach (var spec in catalog.Datasets.Where(d => datasetIds.ContainsKey(d.Key)))
            fieldsAdded += await EnsureFieldsAsync(uow, datasetIds[spec.Key], spec, issues, ct);
        await EnsureDepartmentAsync(catalog, uow, datasetIds.Values, ct);

        var modelsCreated = 0;
        var models = new Dictionary<string, DataModel>(StringComparer.Ordinal);
        foreach (var spec in catalog.Models)
        {
            var (model, created) = await EnsureModelAsync(catalog, uow, user, queryService, tenantContext, spec, datasetIds, issues, ct);
            if (model is not null)
                models[spec.Code] = model;
            if (created)
                modelsCreated++;
        }

        var widgetCodes = catalog.Widgets.Select(w => w.Code).ToList();
        var widgets = (await uow.Repository<Widget>()
                .GetQueryable(x => widgetCodes.Contains(x.Code) && !x.IsDeleted)
                .ToListAsync(ct))
            .ToDictionary(w => w.Code, StringComparer.Ordinal);
        var widgetsCreated = 0;
        var widgetsSkipped = 0;
        foreach (var spec in catalog.Widgets)
        {
            if (widgets.ContainsKey(spec.Code))
            {
                widgetsSkipped++;
                continue;
            }
            if (!models.TryGetValue(spec.ModelCode, out var model))
            {
                issues.Add($"Widget '{spec.Name}': model '{spec.ModelCode}' chưa sẵn sàng.");
                continue;
            }

            var created = await new Widgets.CreateWidgetHandler(uow, queryService).Handle(new Widgets.CreateWidgetCommand
            {
                Code = spec.Code,
                Name = spec.Name,
                Description = $"Ứng dụng {catalog.ShortName}",
                WidgetType = spec.WidgetType,
                ModelId = model.Id,
                Query = spec.Query,
                Visual = spec.Visual is null ? null : JsonSerializer.SerializeToElement(spec.Visual, ConfigJson),
                Tags = [catalog.ShortName, catalog.Tag],
            }, ct);
            if (!created.Success)
            {
                issues.Add($"Widget '{spec.Name}': " + string.Join(" ", created.Errors.Select(e => e.Description)));
                continue;
            }
            await new Widgets.ChangeWidgetStatusHandler(uow).Handle(new Widgets.ChangeWidgetStatusCommand
            {
                Id = created.Data.Id,
                Status = StudioStatuses.Published,
            }, ct);
            widgets[spec.Code] = await uow.Repository<Widget>().GetQueryable(x => x.Id == created.Data.Id).FirstAsync(ct);
            widgetsCreated++;
        }

        var dashboardsCreated = 0;
        var dashboardsSkipped = 0;
        var menuCreated = false;

        var app = await uow.Repository<DashboardApp>()
            .GetQueryable(x => x.Code == catalog.AppCode && !x.IsDeleted)
            .FirstOrDefaultAsync(ct);
        var pageCodes = catalog.Pages.Select(p => p.Code).ToList();
        var dashboards = (await uow.Repository<DynamicDashboard>()
                .GetQueryable(x => pageCodes.Contains(x.Code) && !x.IsDeleted)
                .ToListAsync(ct))
            .ToDictionary(d => d.Code, StringComparer.Ordinal);
        var buildable = catalog.Pages
            .Where(p => !dashboards.ContainsKey(p.Code) && MissingWidgets(p, widgets).Count == 0)
            .ToList();
        if (app is null && (buildable.Count > 0 || dashboards.Count > 0))
        {
            var createdApp = await new Apps.CreateAppHandler(uow).Handle(new Apps.CreateAppCommand
            {
                Code = catalog.AppCode,
                Name = catalog.AppName,
                Icon = catalog.AppIcon,
                Description = catalog.AppDescription,
                DepartmentCodes = [catalog.Department],
                Appearance = JsonSerializer.SerializeToElement(new { navLayout = "side" }),
                AccessMode = AppAccessModes.Sharing,
                Status = StudioStatuses.Published,
                SortOrder = 10,
            }, ct);
            if (!createdApp.Success)
            {
                issues.Add($"Không tạo được ứng dụng {catalog.ShortName}: " + string.Join(" ", createdApp.Errors.Select(e => e.Description)));
                return Result();
            }
            app = await uow.Repository<DashboardApp>().GetQueryable(x => x.Id == createdApp.Data.Id).FirstAsync(ct);
        }

        foreach (var page in catalog.Pages)
        {
            if (dashboards.ContainsKey(page.Code))
            {
                dashboardsSkipped++;
                continue;
            }
            var missing = MissingWidgets(page, widgets);
            if (missing.Count > 0)
            {
                issues.Add($"Page '{page.Name}': thiếu widget {string.Join(", ", missing)} — chưa dựng.");
                continue;
            }
            if (app is null)
                break;

            var dashboard = await CreateDashboardAsync(catalog, uow, user, app, page, widgets, models, issues, ct);
            if (dashboard is null)
                continue;
            dashboards[page.Code] = dashboard;
            dashboardsCreated++;
        }

        if (app is not null && !await uow.Repository<MenuNode>().GetQueryable(x => x.AppId == app.Id && !x.IsDeleted).AnyAsync(ct))
        {
            var absent = catalog.Pages.Where(p => !dashboards.ContainsKey(p.Code)).Select(p => p.Name).ToList();
            if (absent.Count > 0)
            {
                issues.Add($"Chưa tạo menu {catalog.ShortName} vì còn thiếu page: {string.Join(", ", absent)}. Chạy lại seed sau khi dữ liệu đã đồng bộ.");
            }
            else
            {
                var saved = await new Apps.SaveAppMenuHandler(uow).Handle(new Apps.SaveAppMenuCommand
                {
                    AppId = app.Id,
                    Nodes = catalog.Menu.Select(n => ToMenuNode(n, dashboards)).ToList(),
                }, ct);
                if (saved.Success)
                    menuCreated = true;
                else
                    issues.Add($"Không lưu được menu {catalog.ShortName}: " + string.Join(" ", saved.Errors.Select(e => e.Description)));
            }
        }

        return Result();

        SalesAppSeedResult Result() => new(datasetIds.Count, fieldsAdded, modelsCreated, widgetsCreated, widgetsSkipped,
            dashboardsCreated, dashboardsSkipped, menuCreated, app?.Id, issues);
    }

    private static async Task<Dictionary<string, Guid>> ResolveDatasetsAsync(AppCatalog catalog, IApplicationUnitOfWork uow, List<string> issues, CancellationToken ct)
    {
        var all = await uow.Repository<DataDataset>()
            .GetQueryable(x => !x.IsDeleted)
            .Select(x => new { x.Id, x.Code, x.Name, x.Kind, x.ExternalRef, x.RowCount })
            .ToListAsync(ct);

        var result = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var spec in catalog.Datasets)
        {
            var matches = all.Where(d =>
                    (spec.Code is not null && d.Code == spec.Code)
                    || (spec.LarkTableId is not null
                        && (d.Code.EndsWith("_" + spec.LarkTableId, StringComparison.Ordinal)
                            || (d.ExternalRef ?? "").EndsWith(":" + spec.LarkTableId, StringComparison.Ordinal))))
                .ToList();
            if (matches.Count == 0)
                matches = all.Where(d => d.Name == spec.NameSuffix || d.Name.EndsWith(" / " + spec.NameSuffix, StringComparison.Ordinal)).ToList();

            if (matches.Count == 0)
            {
                issues.Add($"Chưa có dataset '{spec.NameSuffix}' trong Kho dữ liệu — bỏ qua phần dùng dataset này.");
                continue;
            }
            var chosen = matches.OrderByDescending(d => d.RowCount).First();
            if (matches.Count > 1)
                issues.Add($"Có {matches.Count} dataset khớp '{spec.NameSuffix}' — dùng '{chosen.Name}' ({chosen.RowCount} dòng).");
            result[spec.Key] = chosen.Id;
        }
        return result;
    }

    private static async Task<int> EnsureFieldsAsync(IApplicationUnitOfWork uow, Guid datasetId, SalesDatasetSpec spec,
        List<string> issues, CancellationToken ct)
    {
        var existing = await uow.Repository<DatasetField>()
            .GetQueryable(x => x.DatasetId == datasetId && !x.IsDeleted)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Key)
            .ToListAsync(ct);
        var keys = existing.Select(f => f.Key).ToHashSet(StringComparer.Ordinal);
        var missing = spec.Fields.Where(f => !keys.Contains(f.Key)).ToList();
        if (missing.Count == 0)
            return 0;

        var fields = existing.Where(f => f.Status != "deprecated").Select(DatasetFieldRules.ToDto).Concat(missing).ToList();
        var saved = await new SaveDatasetFieldsHandler(uow).Handle(new SaveDatasetFieldsCommand { DatasetId = datasetId, Fields = fields }, ct);
        if (!saved.Success)
        {
            issues.Add($"Dataset '{spec.NameSuffix}': không lưu được định nghĩa trường — " +
                       string.Join(" ", saved.Errors.Select(e => e.Description)));
            return 0;
        }
        return missing.Count;
    }

    private static async Task EnsureDepartmentAsync(AppCatalog catalog, IApplicationUnitOfWork uow, IEnumerable<Guid> datasetIds, CancellationToken ct)
    {
        var ids = datasetIds.Distinct().ToList();
        var assigned = await uow.Repository<DatasetDepartmentAssignment>()
            .GetQueryable(x => ids.Contains(x.DatasetId) && x.DepartmentCode == catalog.Department && !x.IsDeleted)
            .Select(x => x.DatasetId)
            .ToListAsync(ct);
        var toAdd = ids.Except(assigned).Select(id => new DatasetDepartmentAssignment
        {
            Id = Guid.NewGuid(),
            DatasetId = id,
            DepartmentCode = catalog.Department,
        }).ToList();
        if (toAdd.Count == 0)
            return;
        await uow.Repository<DatasetDepartmentAssignment>().AddRangeAsync(toAdd, ct);
        await uow.SaveChangesAsync();
    }

    private static async Task<(DataModel? Model, bool Created)> EnsureModelAsync(AppCatalog catalog, IApplicationUnitOfWork uow,
        IAuthenticatedUserService user, IModelQueryService queryService, ITenantContext tenantContext,
        SalesModelSpec spec, IReadOnlyDictionary<string, Guid> datasetIds, List<string> issues, CancellationToken ct)
    {
        var repo = uow.Repository<DataModel>();
        var existing = await repo.GetQueryable(x => x.Code == spec.Code && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (existing?.PublishedVersion is not null)
            return (existing, false);

        var absent = spec.Sources.Where(s => !datasetIds.ContainsKey(s.Dataset)).Select(s => s.Dataset).ToList();
        if (absent.Count > 0)
        {
            issues.Add($"Model '{spec.Name}': thiếu dataset {string.Join(", ", absent)}.");
            return (null, false);
        }

        var definition = spec.Build(datasetIds);
        Guid modelId;
        if (existing is null)
        {
            var created = await new CreateDataModelHandler(uow, tenantContext).Handle(new CreateDataModelCommand
            {
                Code = spec.Code,
                Name = spec.Name,
                Description = spec.Description,
                Definition = definition,
            }, ct);
            if (!created.Success)
            {
                issues.Add($"Model '{spec.Name}': " + string.Join(" ", created.Errors.Select(e => e.Description)));
                return (null, false);
            }
            modelId = created.Data.Id;
        }
        else
        {
            if (existing.IsSystem)
            {
                issues.Add($"Mã model '{spec.Code}' đang là model hệ thống — bỏ qua.");
                return (null, false);
            }
            var updated = await new UpdateDataModelDraftHandler(uow, tenantContext).Handle(new UpdateDataModelDraftCommand
            {
                Id = existing.Id,
                Name = spec.Name,
                Description = spec.Description,
                Definition = definition,
            }, ct);
            if (!updated.Success)
            {
                issues.Add($"Model '{spec.Name}': " + string.Join(" ", updated.Errors.Select(e => e.Description)));
                return (null, false);
            }
            modelId = existing.Id;
        }

        var published = await new PublishDataModelHandler(uow, tenantContext, user, queryService).Handle(
            new PublishDataModelCommand { Id = modelId, ChangeNote = $"Seed ứng dụng {catalog.ShortName}" }, ct);
        if (!published.Success)
        {
            issues.Add($"Model '{spec.Name}': không xuất bản được — " + string.Join(" ", published.Errors.Select(e => e.Description)));
            return (null, false);
        }
        return (await repo.GetQueryable(x => x.Id == modelId).FirstAsync(ct), true);
    }

    private static List<string> MissingWidgets(SalesPageSpec page, IReadOnlyDictionary<string, Widget> widgets)
        => page.Items.Where(i => i.Widget is not null && !widgets.ContainsKey(i.Widget)).Select(i => i.Widget!).Distinct().ToList();

    private static async Task<DynamicDashboard?> CreateDashboardAsync(AppCatalog catalog, IApplicationUnitOfWork uow, IAuthenticatedUserService user,
        DashboardApp app, SalesPageSpec page, IReadOnlyDictionary<string, Widget> widgets,
        IReadOnlyDictionary<string, DataModel> models, List<string> issues, CancellationToken ct)
    {
        var draft = BuildDraft(catalog, page, widgets, models);
        var widgetTypes = draft.Items
            .Where(i => i.WidgetId is not null)
            .Select(i => widgets.Values.First(w => w.Id == i.WidgetId))
            .DistinctBy(w => w.Id)
            .ToDictionary(w => w.Id, w => w.WidgetType);
        var layoutIssues = Dashboards.DashboardLayoutRules.Validate(draft, widgetTypes);
        if (layoutIssues.Count > 0)
        {
            issues.Add($"Page '{page.Name}': " + string.Join(" ", layoutIssues));
            return null;
        }

        var dashboard = new DynamicDashboard
        {
            Id = Guid.NewGuid(),
            AppId = app.Id,
            Code = page.Code,
            Name = page.Name,
            Icon = page.Icon,
            Description = $"Ứng dụng {catalog.ShortName}",
            Status = StudioStatuses.Draft,
            DraftLayoutJson = draft.ToJson(),
            SettingsJson = "{\"allowExport\":true,\"aiChat\":true}",
            HasUnpublishedChanges = true,
        };
        await uow.Repository<DynamicDashboard>().AddAsync(dashboard, ct);
        await Dashboards.DashboardRules.SyncRowsAsync(uow, dashboard.Id, draft, ct);
        await uow.SaveChangesAsync();

        var published = await new Dashboards.PublishDashboardHandler(uow, user).Handle(
            new Dashboards.PublishDashboardCommand { Id = dashboard.Id, ChangeNote = $"Seed ứng dụng {catalog.ShortName}" }, ct);
        if (!published.Success)
        {
            issues.Add($"Page '{page.Name}': " + string.Join(" ", published.Errors.Select(e => e.Description)));
            return null;
        }
        return await uow.Repository<DynamicDashboard>().GetQueryable(x => x.Id == dashboard.Id).FirstAsync(ct);
    }

    public static Dashboards.DashboardDraft BuildDraft(AppCatalog catalog, SalesPageSpec page, IReadOnlyDictionary<string, Widget> widgets,
        IReadOnlyDictionary<string, DataModel> models)
    {
        var refs = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var items = new List<Dashboards.DashboardDraftItem>();
        var modelKeysByItem = new Dictionary<Guid, IReadOnlySet<string>>();
        foreach (var spec in page.Items)
        {
            var id = Guid.NewGuid();
            if (spec.Ref is not null)
                refs[spec.Ref] = id;

            Widget? widget = spec.Widget is null ? null : widgets[spec.Widget];
            if (widget is not null)
            {
                var widgetSpec = catalog.Widgets.First(w => w.Code == spec.Widget);
                modelKeysByItem[id] = catalog.Models.First(m => m.Code == widgetSpec.ModelCode).Keys;
            }

            items.Add(new Dashboards.DashboardDraftItem
            {
                Id = id,
                Type = widget is null ? DashboardItemTypes.Element : DashboardItemTypes.Widget,
                WidgetId = widget?.Id,
                WidgetVersion = widget?.Version,
                ElementType = spec.Element,
                Config = spec.Config is null ? null : JsonSerializer.SerializeToElement(spec.Config, ConfigJson),
                ParentId = spec.Parent is null ? null : refs[spec.Parent],
                TabKey = spec.Tab,
                Layout = new Dashboards.ItemLayout { Lg = new Dashboards.GridRect { X = spec.X, Y = spec.Y, W = spec.W, H = spec.H } },
            });
        }

        var filters = page.Filters.Select(f => new Dashboards.DashboardDraftFilter
        {
            Key = f.Key,
            Label = f.Label,
            Type = f.Type,
            Placement = "bar",
            OptionsSource = f.OptionsModel is not null && models.TryGetValue(f.OptionsModel, out var optionsModel)
                ? new Dashboards.FilterOptionsSource { ModelId = optionsModel.Id, Field = f.OptionsField }
                : null,
            Mappings = modelKeysByItem.Select(kv =>
            {
                var field = f.Fields.FirstOrDefault(kv.Value.Contains);
                return new Dashboards.FilterMapping { ItemId = kv.Key, Field = field, Ignore = field is null };
            }).ToList(),
        }).ToList();

        return new Dashboards.DashboardDraft { Items = items, Filters = filters };
    }

    private static Apps.MenuNodeDto ToMenuNode(SalesMenuSpec node, IReadOnlyDictionary<string, DynamicDashboard> dashboards)
        => node.Page is null
            ? new Apps.MenuNodeDto
            {
                NodeType = MenuNodeTypes.Group,
                Title = node.Title,
                Icon = node.Icon,
                Children = node.Children.Select(c => ToMenuNode(c, dashboards)).ToList(),
            }
            : new Apps.MenuNodeDto
            {
                NodeType = MenuNodeTypes.Dashboard,
                Title = node.Title,
                Icon = node.Icon,
                DashboardId = dashboards[node.Page].Id,
            };
}
