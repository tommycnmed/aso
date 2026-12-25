using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.Commerce;
using AppCore.Domain.Entities.Metrics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Dashboard;

public record DashboardKpisDto
{
    public decimal Revenue { get; set; }
    public decimal RevenueChange { get; set; }
    public decimal Profit { get; set; }
    public decimal ProfitChange { get; set; }
    public decimal Gmv { get; set; }
    public decimal GmvChange { get; set; }
    public decimal Roas { get; set; }
    public decimal RoasChange { get; set; }
    public int Orders { get; set; }
    public decimal OrdersChange { get; set; }
    public decimal Aov { get; set; }
    public decimal AovChange { get; set; }
}

public record RevenuePointDto
{
    public string Date { get; set; } = null!;
    public decimal Revenue { get; set; }
    public decimal Profit { get; set; }
}

public record CategoryMixItemDto
{
    public string Category { get; set; } = null!;
    public decimal Gmv { get; set; }
    public decimal Revenue { get; set; }
}

public record SubTenantMixItemDto
{
    public Guid? SubTenantId { get; set; }
    public string Name { get; set; } = null!;
    public decimal Gmv { get; set; }
    public decimal Revenue { get; set; }
    public decimal Profit { get; set; }
}

public record TopProductDto
{
    public Guid Id { get; set; }
    public Guid? SubTenantId { get; set; }
    public string Sku { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Category { get; set; } = null!;
    public decimal Gmv { get; set; }
    public decimal Revenue { get; set; }
    public int Orders { get; set; }
    public decimal ConversionRate { get; set; }
    public decimal Profit { get; set; }
    public decimal Trend { get; set; }
}

public record TopCreatorDto
{
    public Guid Id { get; set; }
    public Guid? SubTenantId { get; set; }
    public string Handle { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Group { get; set; } = null!;
    public string Status { get; set; } = null!;
    public decimal Gmv { get; set; }
    public int Orders { get; set; }
    public decimal ConversionRate { get; set; }
    public decimal Commission { get; set; }
    public decimal NetProfit { get; set; }
}

public record CampaignSummaryDto
{
    public Guid Id { get; set; }
    public Guid? SubTenantId { get; set; }
    public string Name { get; set; } = null!;
    public decimal Budget { get; set; }
    public decimal Cost { get; set; }
    public decimal Gmv { get; set; }
    public decimal Roas { get; set; }
    public decimal Roi { get; set; }
    public decimal Profit { get; set; }
    public string Status { get; set; } = null!;
}

public record DashboardIssueDto
{
    public string Type { get; set; } = null!;
    public string Severity { get; set; } = null!;
    public string Subject { get; set; } = null!;
    public string Metric { get; set; } = null!;
    public string Threshold { get; set; } = null!;
    public string Status { get; set; } = "pending";
}

public record ConnectionsSummaryDto
{
    public int Total { get; set; }
    public int Healthy { get; set; }
    public DateTimeOffset? LastSyncAt { get; set; }
}

public record DashboardOverviewDto
{
    public string Period { get; set; } = null!;
    public Guid? SubTenantId { get; set; }
    public DashboardKpisDto Kpis { get; set; } = new();
    public List<RevenuePointDto> RevenueSeries { get; set; } = [];
    public List<CategoryMixItemDto> CategoryMix { get; set; } = [];
    public List<SubTenantMixItemDto> SubTenantMix { get; set; } = [];
    public List<TopProductDto> TopProducts { get; set; } = [];
    public List<TopCreatorDto> TopCreators { get; set; } = [];
    public List<CampaignSummaryDto> Campaigns { get; set; } = [];
    public List<DashboardIssueDto> Issues { get; set; } = [];
    public ConnectionsSummaryDto Connections { get; set; } = new();
}

public record GetDashboardOverviewQuery : IRequest<BaseResult<DashboardOverviewDto>>
{
    public string Period { get; set; } = "30d";
    public Guid? SubTenantId { get; set; }
}

public class GetDashboardOverviewHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<GetDashboardOverviewQuery, BaseResult<DashboardOverviewDto>>
{
    public async Task<BaseResult<DashboardOverviewDto>> Handle(GetDashboardOverviewQuery request, CancellationToken ct)
    {
        var days = ParsePeriodDays(request.Period);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var currentStart = today.AddDays(-(days - 1));
        var previousEnd = currentStart.AddDays(-1);
        var previousStart = previousEnd.AddDays(-(days - 1));
        var subTenantId = request.SubTenantId;

        var snapshots = await uow.Repository<DashboardMetricSnapshot>().GetAllAsync(
            x => !x.IsDeleted
                 && x.PeriodStart >= previousStart
                 && x.PeriodStart <= today
                 && (subTenantId == null || x.SubTenantId == subTenantId), ct);

        var products = await uow.Repository<Product>().GetAllAsync(
            x => !x.IsDeleted && (subTenantId == null || x.SubTenantId == subTenantId), ct);

        var creators = await uow.Repository<Creator>().GetAllAsync(
            x => !x.IsDeleted && (subTenantId == null || x.SubTenantId == subTenantId), ct);

        var campaigns = await uow.Repository<Campaign>().GetAllAsync(
            x => !x.IsDeleted && (subTenantId == null || x.SubTenantId == subTenantId), ct);

        var connections = await uow.Repository<Connection>().GetAllAsync(x => !x.IsDeleted, ct);
        var subTenants = await uow.Repository<SubTenant>().GetAllAsync(x => !x.IsDeleted, ct);

        var current = snapshots.Where(x => x.PeriodStart >= currentStart).ToList();
        var previous = snapshots.Where(x => x.PeriodStart < currentStart).ToList();

        var overview = new DashboardOverviewDto
        {
            Period = $"{days}d",
            SubTenantId = subTenantId,
            Kpis = BuildKpis(current, previous),
            RevenueSeries = current
                .GroupBy(x => x.PeriodStart)
                .OrderBy(g => g.Key)
                .Select(g => new RevenuePointDto
                {
                    Date = g.Key.ToString("yyyy-MM-dd"),
                    Revenue = g.Sum(x => x.Revenue),
                    Profit = g.Sum(x => x.Profit),
                })
                .ToList(),
            CategoryMix = products
                .GroupBy(x => x.Category)
                .Select(g => new CategoryMixItemDto
                {
                    Category = g.Key,
                    Gmv = g.Sum(x => x.Gmv),
                    Revenue = g.Sum(x => x.Revenue),
                })
                .OrderByDescending(x => x.Gmv)
                .ToList(),
            SubTenantMix = BuildSubTenantMix(current, subTenants),
            TopProducts = products
                .OrderByDescending(x => x.Gmv)
                .Take(5)
                .Select(x => new TopProductDto
                {
                    Id = x.Id,
                    SubTenantId = x.SubTenantId,
                    Sku = x.Sku,
                    Name = x.Name,
                    Category = x.Category,
                    Gmv = x.Gmv,
                    Revenue = x.Revenue,
                    Orders = x.Orders,
                    ConversionRate = x.ConversionRate,
                    Profit = x.Profit,
                    Trend = x.TrendPct,
                })
                .ToList(),
            TopCreators = creators
                .OrderByDescending(x => x.Gmv)
                .Take(5)
                .Select(x => new TopCreatorDto
                {
                    Id = x.Id,
                    SubTenantId = x.SubTenantId,
                    Handle = x.Handle,
                    Name = x.Name,
                    Group = x.GroupName,
                    Status = x.Status,
                    Gmv = x.Gmv,
                    Orders = x.Orders,
                    ConversionRate = x.ConversionRate,
                    Commission = x.Commission,
                    NetProfit = x.NetProfit,
                })
                .ToList(),
            Campaigns = campaigns
                .OrderByDescending(x => x.Gmv)
                .Take(10)
                .Select(x => new CampaignSummaryDto
                {
                    Id = x.Id,
                    SubTenantId = x.SubTenantId,
                    Name = x.Name,
                    Budget = x.Budget,
                    Cost = x.Cost,
                    Gmv = x.Gmv,
                    Roas = x.Roas,
                    Roi = x.Roi,
                    Profit = x.Profit,
                    Status = x.Status,
                })
                .ToList(),
            Issues = BuildIssues(campaigns, connections),
            Connections = new ConnectionsSummaryDto
            {
                Total = connections.Count,
                Healthy = connections.Count(x =>
                    string.Equals(x.HealthStatus, "healthy", StringComparison.OrdinalIgnoreCase)),
                LastSyncAt = connections.Select(x => x.LastSyncAt).Max(),
            },
        };

        return BaseResult<DashboardOverviewDto>.Ok(overview);
    }

    private static int ParsePeriodDays(string? period)
        => period?.Trim().ToLowerInvariant() switch
        {
            "7d" => 7,
            "90d" => 90,
            _ => 30,
        };

    private static DashboardKpisDto BuildKpis(
        IReadOnlyCollection<DashboardMetricSnapshot> current,
        IReadOnlyCollection<DashboardMetricSnapshot> previous)
    {
        var revenue = current.Sum(x => x.Revenue);
        var prevRevenue = previous.Sum(x => x.Revenue);
        var profit = current.Sum(x => x.Profit);
        var prevProfit = previous.Sum(x => x.Profit);
        var gmv = current.Sum(x => x.Gmv);
        var prevGmv = previous.Sum(x => x.Gmv);
        var adCost = current.Sum(x => x.AdCost);
        var prevAdCost = previous.Sum(x => x.AdCost);
        var orders = current.Sum(x => x.Orders);
        var prevOrders = previous.Sum(x => x.Orders);

        var roas = adCost > 0 ? gmv / adCost : 0m;
        var prevRoas = prevAdCost > 0 ? prevGmv / prevAdCost : 0m;
        var aov = orders > 0 ? revenue / orders : 0m;
        var prevAov = prevOrders > 0 ? prevRevenue / prevOrders : 0m;

        return new DashboardKpisDto
        {
            Revenue = revenue,
            RevenueChange = ChangePct(revenue, prevRevenue),
            Profit = profit,
            ProfitChange = ChangePct(profit, prevProfit),
            Gmv = gmv,
            GmvChange = ChangePct(gmv, prevGmv),
            Roas = Math.Round(roas, 2),
            RoasChange = Math.Round(roas - prevRoas, 2),
            Orders = orders,
            OrdersChange = ChangePct(orders, prevOrders),
            Aov = Math.Round(aov, 0),
            AovChange = ChangePct(aov, prevAov),
        };
    }

    private static List<SubTenantMixItemDto> BuildSubTenantMix(
        IReadOnlyCollection<DashboardMetricSnapshot> current,
        IReadOnlyList<SubTenant> subTenants)
    {
        var names = subTenants.ToDictionary(x => x.Id, x => x.Name);

        return current
            .GroupBy(x => x.SubTenantId)
            .Select(g => new SubTenantMixItemDto
            {
                SubTenantId = g.Key,
                Name = g.Key != null && names.TryGetValue(g.Key.Value, out var name) ? name : "Toàn công ty",
                Gmv = g.Sum(x => x.Gmv),
                Revenue = g.Sum(x => x.Revenue),
                Profit = g.Sum(x => x.Profit),
            })
            .OrderByDescending(x => x.Gmv)
            .ToList();
    }

    private static List<DashboardIssueDto> BuildIssues(
        IReadOnlyList<Campaign> campaigns,
        IReadOnlyList<Connection> connections)
    {
        var issues = new List<DashboardIssueDto>();

        foreach (var campaign in campaigns.Where(x => x.Profit < 0))
        {
            issues.Add(new DashboardIssueDto
            {
                Type = "campaign",
                Severity = campaign.Profit <= -10_000_000m ? "high" : "medium",
                Subject = campaign.Name,
                Metric = "Lợi nhuận",
                Threshold = "≥ 0",
                Status = "pending",
            });
        }

        foreach (var campaign in campaigns.Where(x => x.Profit >= 0 && x.Cost > 0 && x.Roas > 0 && x.Roas < 2))
        {
            issues.Add(new DashboardIssueDto
            {
                Type = "campaign",
                Severity = campaign.Roas < 1.5m ? "high" : "medium",
                Subject = campaign.Name,
                Metric = $"ROAS {campaign.Roas:0.0}",
                Threshold = "≥ 2.0",
                Status = "pending",
            });
        }

        foreach (var connection in connections.Where(x =>
            !string.Equals(x.HealthStatus, "healthy", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(x.LastSyncStatus, "success", StringComparison.OrdinalIgnoreCase)))
        {
            issues.Add(new DashboardIssueDto
            {
                Type = "sync",
                Severity = string.Equals(connection.HealthStatus, "unhealthy", StringComparison.OrdinalIgnoreCase)
                    ? "high"
                    : "medium",
                Subject = connection.Name,
                Metric = $"Sync: {connection.LastSyncStatus}",
                Threshold = "≤ 30 phút",
                Status = "pending",
            });
        }

        return issues
            .OrderBy(x => x.Severity switch { "high" => 0, "medium" => 1, _ => 2 })
            .ToList();
    }

    private static decimal ChangePct(decimal current, decimal previous)
        => previous == 0 ? 0 : Math.Round((current - previous) / previous * 100, 1);
}
