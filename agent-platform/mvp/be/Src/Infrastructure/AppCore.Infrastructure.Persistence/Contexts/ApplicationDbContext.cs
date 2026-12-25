using AppCore.Application.Interfaces;
using AppCore.Domain.Common;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.Ai;
using AppCore.Domain.Entities.Commerce;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.DataStudio;
using AppCore.Domain.Entities.Forms;
using AppCore.Domain.Entities.Masters;
using AppCore.Domain.Entities.Metrics;
using AppCore.Domain.Entities.Reports;
using AppCore.Domain.Entities.Skills;
using AppCore.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Contexts;

public class ApplicationDbContext : DbContext
{
    private readonly IAuthenticatedUserService? authenticatedUser;
    private readonly ITenantContext? tenantContext;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        IAuthenticatedUserService authenticatedUser,
        ITenantContext tenantContext)
        : base(options)
    {
        this.authenticatedUser = authenticatedUser;
        this.tenantContext = tenantContext;
    }

    public DbSet<SubTenant> SubTenants => Set<SubTenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserDepartmentMembership> UserDepartmentMemberships => Set<UserDepartmentMembership>();
    public DbSet<Connection> Connections => Set<Connection>();
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<ChannelBinding> ChannelBindings => Set<ChannelBinding>();
    public DbSet<AiProviderConnection> AiProviderConnections => Set<AiProviderConnection>();
    public DbSet<AgentTeam> AgentTeams => Set<AgentTeam>();
    public DbSet<Agent> Agents => Set<Agent>();
    public DbSet<SyncJob> SyncJobs => Set<SyncJob>();
    public DbSet<SyncCursor> SyncCursors => Set<SyncCursor>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Creator> Creators => Set<Creator>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<DashboardMetricSnapshot> DashboardMetricSnapshots => Set<DashboardMetricSnapshot>();
    public DbSet<ConnectorAuthState> ConnectorAuthStates => Set<ConnectorAuthState>();
    public DbSet<AiChatThread> AiChatThreads => Set<AiChatThread>();
    public DbSet<AiChatMessage> AiChatMessages => Set<AiChatMessage>();
    public DbSet<AiWidgetCommentary> AiWidgetCommentaries => Set<AiWidgetCommentary>();
    public DbSet<AiCommentaryTask> AiCommentaryTasks => Set<AiCommentaryTask>();
    public DbSet<AiCommentaryPlan> AiCommentaryPlans => Set<AiCommentaryPlan>();
    public DbSet<DataDataset> DataDatasets => Set<DataDataset>();
    public DbSet<RawIngestRecord> RawIngestRecords => Set<RawIngestRecord>();
    public DbSet<RawIngestBatch> RawIngestBatches => Set<RawIngestBatch>();
    public DbSet<DatasetDepartmentAssignment> DatasetDepartmentAssignments => Set<DatasetDepartmentAssignment>();
    public DbSet<ConnectorRequestLog> ConnectorRequestLogs => Set<ConnectorRequestLog>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportShare> ReportShares => Set<ReportShare>();

    public DbSet<DatasetField> DatasetFields => Set<DatasetField>();
    public DbSet<DataModel> DataModels => Set<DataModel>();
    public DbSet<DataModelVersion> DataModelVersions => Set<DataModelVersion>();
    public DbSet<DataModelField> DataModelFields => Set<DataModelField>();
    public DbSet<Metric> DataMetrics => Set<Metric>();
    public DbSet<ModelRefreshRun> ModelRefreshRuns => Set<ModelRefreshRun>();
    public DbSet<DataDependency> DataDependencies => Set<DataDependency>();
    public DbSet<DashboardApp> DashboardApps => Set<DashboardApp>();
    public DbSet<Widget> Widgets => Set<Widget>();
    public DbSet<DynamicDashboard> DynamicDashboards => Set<DynamicDashboard>();
    public DbSet<DashboardItem> DashboardItems => Set<DashboardItem>();
    public DbSet<DashboardFilter> DashboardFilters => Set<DashboardFilter>();
    public DbSet<DashboardVersion> DashboardVersions => Set<DashboardVersion>();
    public DbSet<MenuNode> MenuNodes => Set<MenuNode>();
    public DbSet<DashboardAsset> DashboardAssets => Set<DashboardAsset>();
    public DbSet<AppRole> AppRoles => Set<AppRole>();
    public DbSet<AppRoleMember> AppRoleMembers => Set<AppRoleMember>();
    public DbSet<AppRolePagePerm> AppRolePagePerms => Set<AppRolePagePerm>();
    public DbSet<AppRoleDataPerm> AppRoleDataPerms => Set<AppRoleDataPerm>();
    public DbSet<DynamicForm> DynamicForms => Set<DynamicForm>();
    public DbSet<DynamicFormVersion> DynamicFormVersions => Set<DynamicFormVersion>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<SkillVersion> SkillVersions => Set<SkillVersion>();
    public DbSet<SkillAssignment> SkillAssignments => Set<SkillAssignment>();
    public DbSet<SkillCustomization> SkillCustomizations => Set<SkillCustomization>();
    public DbSet<SkillUsageLog> SkillUsageLogs => Set<SkillUsageLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<SubTenant>(e =>
        {
            e.ToTable("sub_tenants");
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.Property(x => x.OverrideConfig).HasColumnType("jsonb");
        });

        builder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasIndex(x => new { x.TenantId, x.Email }).IsUnique().HasFilter("is_deleted = false");
            e.HasIndex(x => x.SubTenantId);
            e.HasIndex(x => x.Role);
            e.HasIndex(x => x.DepartmentCode);
        });

        builder.Entity<Role>(e =>
        {
            e.ToTable("roles");
            e.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        });

        builder.Entity<RolePermission>(e =>
        {
            e.ToTable("role_permissions");
            e.HasIndex(x => x.RoleId);
            e.HasIndex(x => x.PermissionId);
        });

        builder.Entity<UserRole>(e =>
        {
            e.ToTable("user_roles");
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.RoleId);
        });

        builder.Entity<UserDepartmentMembership>(e =>
        {
            e.ToTable("user_department_memberships");
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.DepartmentCode);
        });

        builder.Entity<Connection>(e =>
        {
            e.ToTable("connections");
            e.HasIndex(x => x.ConnectorType);
            e.HasIndex(x => x.HealthStatus);
            e.Property(x => x.Scopes).HasColumnType("text[]");
        });

        builder.Entity<Channel>(e =>
        {
            e.ToTable("channels");
            e.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            e.Property(x => x.Config).HasColumnType("jsonb");
        });

        builder.Entity<ChannelBinding>(e =>
        {
            e.ToTable("channel_bindings");
            e.Property(x => x.Config).HasColumnType("jsonb");
        });

        builder.Entity<AgentTeam>(e =>
        {
            e.ToTable("agent_teams");
            e.HasIndex(x => x.TenantId);
            e.HasIndex(x => new { x.TenantId, x.SubTenantId, x.DepartmentCode });
            e.Property(x => x.Status).HasDefaultValue("active");
        });

        builder.Entity<Agent>(e =>
        {
            e.ToTable("agents");
            e.HasIndex(x => x.TeamId);
            e.HasIndex(x => x.Role);
            e.HasIndex(x => new { x.TenantId, x.SubTenantId, x.DepartmentCode });
        });

        builder.Entity<AiProviderConnection>(e =>
        {
            e.ToTable("ai_provider_connections");
            e.HasIndex(x => new { x.TenantId, x.SubTenantId, x.DepartmentCode });
            e.HasIndex(x => x.ProviderCode);
        });

        builder.Entity<SyncJob>(e =>
        {
            e.ToTable("sync_jobs");
            e.HasIndex(x => x.ConnectionId);
            e.HasIndex(x => x.DatasetId);
            e.HasIndex(x => new { x.ConnectionId, x.Status });
            e.HasIndex(x => new { x.ConnectionId, x.IdempotencyKey }).IsUnique();
            e.Property(x => x.SyncCursorBefore).HasColumnType("jsonb");
            e.Property(x => x.SyncCursorAfter).HasColumnType("jsonb");
        });

        builder.Entity<SyncCursor>(e =>
        {
            e.ToTable("sync_cursors");
            e.HasIndex(x => new { x.ConnectionId, x.TargetEntity }).IsUnique();
            e.Property(x => x.CursorValue).HasColumnType("jsonb");
        });

        builder.Entity<DataDataset>(e =>
        {
            e.ToTable("data_datasets");
            e.HasIndex(x => x.ConnectionId);
            e.HasIndex(x => new { x.TenantId, x.ConnectionId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.Property(x => x.Columns).HasColumnType("text[]");
        });

        builder.Entity<RawIngestRecord>(e =>
        {
            e.ToTable("raw_ingest_records");
            e.HasIndex(x => x.ConnectionId);
            e.HasIndex(x => new { x.DatasetId, x.ExternalId }).IsUnique().HasFilter("batch_id IS NULL");
            e.HasIndex(x => new { x.BatchId, x.ExternalId }).IsUnique().HasFilter("batch_id IS NOT NULL AND is_deleted = false");
            e.Property(x => x.Payload).HasColumnType("jsonb");
        });

        builder.Entity<RawIngestBatch>(e =>
        {
            e.ToTable("raw_ingest_batches");
            e.HasIndex(x => new { x.DatasetId, x.Version }).IsUnique();
        });

        builder.Entity<DatasetDepartmentAssignment>(e =>
        {
            e.ToTable("dataset_department_assignments");
            e.HasIndex(x => x.DatasetId);
            e.HasIndex(x => new { x.DatasetId, x.DepartmentCode }).IsUnique();
        });

        builder.Entity<ConnectorRequestLog>(e =>
        {
            e.ToTable("connector_request_logs");
            e.HasIndex(x => x.ConnectionId);
            e.HasIndex(x => new { x.TenantId, x.ConnectionId, x.RequestedAt });
        });

        builder.Entity<Report>(e =>
        {
            e.ToTable("reports");
            e.HasIndex(x => new { x.TenantId, x.DepartmentCode });
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasIndex(x => x.SubTenantId);
            e.Property(x => x.Status).HasMaxLength(32);
            e.Property(x => x.Source).HasMaxLength(32);
            e.Property(x => x.ContentJson).HasColumnType("jsonb");
        });

        builder.Entity<ReportShare>(e =>
        {
            e.ToTable("report_shares");
            e.HasIndex(x => x.ReportId);
            e.HasIndex(x => new { x.TenantId, x.ToDepartmentCode, x.Status });
            e.Property(x => x.Status).HasMaxLength(32);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasIndex(x => x.TenantId);
            e.HasIndex(x => x.Action);
            e.HasIndex(x => x.OccurredAt);
            e.Property(x => x.InputData).HasColumnType("jsonb");
            e.Property(x => x.OutputData).HasColumnType("jsonb");
            e.Property(x => x.Changes).HasColumnType("jsonb");
        });

        builder.Entity<Product>(e =>
        {
            e.ToTable("products");
            e.HasIndex(x => new { x.TenantId, x.SubTenantId });
            e.HasIndex(x => x.Category);
            e.Property(x => x.Gmv).HasPrecision(18, 2);
            e.Property(x => x.Revenue).HasPrecision(18, 2);
            e.Property(x => x.Profit).HasPrecision(18, 2);
            e.Property(x => x.ConversionRate).HasPrecision(8, 4);
            e.Property(x => x.TrendPct).HasPrecision(8, 2);
        });

        builder.Entity<Creator>(e =>
        {
            e.ToTable("creators");
            e.HasIndex(x => new { x.TenantId, x.SubTenantId });
            e.HasIndex(x => x.Status);
            e.Property(x => x.Gmv).HasPrecision(18, 2);
            e.Property(x => x.Commission).HasPrecision(18, 2);
            e.Property(x => x.NetProfit).HasPrecision(18, 2);
            e.Property(x => x.ConversionRate).HasPrecision(8, 4);
        });

        builder.Entity<Campaign>(e =>
        {
            e.ToTable("campaigns");
            e.HasIndex(x => new { x.TenantId, x.SubTenantId });
            e.HasIndex(x => x.Status);
            e.Property(x => x.Budget).HasPrecision(18, 2);
            e.Property(x => x.Cost).HasPrecision(18, 2);
            e.Property(x => x.Gmv).HasPrecision(18, 2);
            e.Property(x => x.Profit).HasPrecision(18, 2);
            e.Property(x => x.Roas).HasPrecision(8, 2);
            e.Property(x => x.Roi).HasPrecision(8, 2);
        });

        builder.Entity<DashboardMetricSnapshot>(e =>
        {
            e.ToTable("dashboard_metric_snapshots");
            e.HasIndex(x => new { x.TenantId, x.SubTenantId, x.PeriodStart }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.PeriodStart });
            e.Property(x => x.Revenue).HasPrecision(18, 2);
            e.Property(x => x.Profit).HasPrecision(18, 2);
            e.Property(x => x.Gmv).HasPrecision(18, 2);
            e.Property(x => x.AdCost).HasPrecision(18, 2);
        });

        builder.Entity<AiChatThread>(e =>
        {
            e.ToTable("ai_chat_threads");
            e.HasIndex(x => new { x.TenantId, x.UserId, x.ContextType, x.ContextKey });
            e.HasIndex(x => x.LastMessageAtUtc);
        });

        builder.Entity<AiChatMessage>(e =>
        {
            e.ToTable("ai_chat_messages");
            e.HasIndex(x => x.ThreadId);
            e.Property(x => x.SnapshotJson).HasColumnType("jsonb");
        });

        builder.Entity<AiWidgetCommentary>(e =>
        {
            e.ToTable("ai_widget_commentaries");
            e.HasIndex(x => new { x.TenantId, x.WidgetKey, x.PeriodType });
            e.HasIndex(x => new { x.TenantId, x.WidgetId, x.SubTenantId, x.DepartmentCode, x.Frequency, x.PeriodFrom });
            e.Property(x => x.SnapshotJson).HasColumnType("jsonb");
            e.Property(x => x.ContentJson).HasColumnType("jsonb");
            e.Property(x => x.HistoryJson).HasColumnType("jsonb");
            e.Property(x => x.Frequency).HasMaxLength(20);
            e.Property(x => x.PeriodKey).HasMaxLength(20);
            e.Property(x => x.ProviderCode).HasMaxLength(64);
        });

        builder.Entity<AiCommentaryTask>(e =>
        {
            e.ToTable("ai_commentary_tasks");
            e.HasIndex(x => new { x.TenantId, x.WidgetId, x.SubTenantId, x.DepartmentCode, x.Frequency, x.PeriodKey })
                .IsUnique().HasFilter("is_deleted = false").AreNullsDistinct(false);
            e.HasIndex(x => new { x.Status, x.NextAttemptAt });
            e.Property(x => x.DepartmentCode).HasMaxLength(50);
            e.Property(x => x.Frequency).HasMaxLength(20);
            e.Property(x => x.PeriodKey).HasMaxLength(20);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.Trigger).HasMaxLength(20);
            e.Property(x => x.ErrorCode).HasMaxLength(50);
            e.Property(x => x.ErrorMessage).HasMaxLength(2000);
        });

        builder.Entity<AiCommentaryPlan>(e =>
        {
            e.ToTable("ai_commentary_plans");
            e.HasIndex(x => new { x.TenantId, x.PlanDate }).IsUnique().HasFilter("is_deleted = false");
            e.Property(x => x.Message).HasMaxLength(2000);
        });

        builder.Entity<DatasetField>(e =>
        {
            e.ToTable("dh_dataset_fields");
            e.HasIndex(x => x.DatasetId);
            e.HasIndex(x => new { x.TenantId, x.DatasetId, x.Key }).IsUnique().HasFilter("is_deleted = false");
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.JsonPath).HasMaxLength(500);
            e.Property(x => x.Label).HasMaxLength(200);
            e.Property(x => x.DataType).HasMaxLength(20);
            e.Property(x => x.DisplayType).HasMaxLength(30);
            e.Property(x => x.OnError).HasMaxLength(20);
            e.Property(x => x.SemanticTag).HasMaxLength(50);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.ValidRatio).HasPrecision(5, 2);
            e.Property(x => x.ParseOptionsJson).HasColumnType("jsonb");
            e.Property(x => x.EnumMapJson).HasColumnType("jsonb");
            e.Property(x => x.OptionColorsJson).HasColumnType("jsonb");
        });

        builder.Entity<DataModel>(e =>
        {
            e.ToTable("dh_data_models");
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasIndex(x => x.SubTenantId);
            e.Property(x => x.Code).HasMaxLength(100);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.StorageMode).HasMaxLength(20);
            e.Property(x => x.PhysicalTable).HasMaxLength(100);
            e.Property(x => x.DraftDefinitionJson).HasColumnType("jsonb");
            e.Property(x => x.RefreshPolicyJson).HasColumnType("jsonb");
        });

        builder.Entity<DataModelVersion>(e =>
        {
            e.ToTable("dh_data_model_versions");
            e.HasIndex(x => new { x.ModelId, x.Version }).IsUnique();
            e.Property(x => x.DefinitionJson).HasColumnType("jsonb");
        });

        builder.Entity<DataModelField>(e =>
        {
            e.ToTable("dh_data_model_fields");
            e.HasIndex(x => new { x.ModelId, x.Version, x.Key }).IsUnique();
            e.Property(x => x.Key).HasMaxLength(150);
            e.Property(x => x.Label).HasMaxLength(200);
            e.Property(x => x.DataType).HasMaxLength(20);
            e.Property(x => x.DisplayType).HasMaxLength(30);
            e.Property(x => x.Role).HasMaxLength(20);
            e.Property(x => x.DefaultAgg).HasMaxLength(20);
            e.Property(x => x.Format).HasMaxLength(50);
            e.Property(x => x.SemanticTag).HasMaxLength(50);
        });

        builder.Entity<Metric>(e =>
        {
            e.ToTable("dh_metrics");
            e.HasIndex(x => new { x.TenantId, x.ModelId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.Property(x => x.Code).HasMaxLength(100);
            e.Property(x => x.Label).HasMaxLength(200);
            e.Property(x => x.Format).HasMaxLength(50);
            e.Property(x => x.Status).HasMaxLength(20);
        });

        builder.Entity<ModelRefreshRun>(e =>
        {
            e.ToTable("dh_model_refresh_runs");
            e.HasIndex(x => new { x.ModelId, x.StartedAt });
            e.Property(x => x.Trigger).HasMaxLength(20);
            e.Property(x => x.Status).HasMaxLength(20);
        });

        builder.Entity<DataDependency>(e =>
        {
            e.ToTable("dh_dependencies");
            e.HasIndex(x => new { x.TenantId, x.TargetType, x.TargetId });
            e.HasIndex(x => new { x.SourceType, x.SourceId });
            e.Property(x => x.SourceType).HasMaxLength(20);
            e.Property(x => x.TargetType).HasMaxLength(20);
            e.Property(x => x.Fields).HasColumnType("text[]");
        });

        builder.Entity<DashboardApp>(e =>
        {
            e.ToTable("db_apps");
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.HasIndex(x => x.DepartmentCodes).HasMethod("gin");
            e.Property(x => x.Code).HasMaxLength(100);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Icon).HasMaxLength(100);
            e.Property(x => x.AccessMode).HasMaxLength(20);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.DepartmentCodes).HasColumnType("text[]");
            e.Property(x => x.AppearanceJson).HasColumnType("jsonb");
        });

        builder.Entity<Widget>(e =>
        {
            e.ToTable("db_widgets");
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.HasIndex(x => new { x.TenantId, x.WidgetType, x.Status });
            e.HasIndex(x => x.ModelId);
            e.Property(x => x.Code).HasMaxLength(100);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.WidgetType).HasMaxLength(30);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.Tags).HasColumnType("text[]");
            e.Property(x => x.QueryJson).HasColumnType("jsonb");
            e.Property(x => x.VisualJson).HasColumnType("jsonb");
            e.Property(x => x.InteractionsJson).HasColumnType("jsonb");
        });

        builder.Entity<DynamicDashboard>(e =>
        {
            e.ToTable("db_dashboards");
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.HasIndex(x => new { x.TenantId, x.AppId });
            e.Property(x => x.Code).HasMaxLength(100);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Icon).HasMaxLength(100);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.LockedBy).HasMaxLength(100);
            e.Property(x => x.LockedByName).HasMaxLength(200);
            e.Property(x => x.DraftLayoutJson).HasColumnType("jsonb");
            e.Property(x => x.SettingsJson).HasColumnType("jsonb");
        });

        builder.Entity<DashboardItem>(e =>
        {
            e.ToTable("db_dashboard_items");
            e.HasIndex(x => new { x.DashboardId, x.SortOrder });
            e.HasIndex(x => x.WidgetId);
            e.Property(x => x.TabKey).HasMaxLength(50);
            e.Property(x => x.ItemType).HasMaxLength(20);
            e.Property(x => x.ElementType).HasMaxLength(30);
            e.Property(x => x.ConfigJson).HasColumnType("jsonb");
            e.Property(x => x.LayoutJson).HasColumnType("jsonb");
            e.Property(x => x.VisibilityJson).HasColumnType("jsonb");
        });

        builder.Entity<DashboardFilter>(e =>
        {
            e.ToTable("db_dashboard_filters");
            e.HasIndex(x => new { x.DashboardId, x.Key }).IsUnique().HasFilter("is_deleted = false");
            e.Property(x => x.Key).HasMaxLength(50);
            e.Property(x => x.Label).HasMaxLength(200);
            e.Property(x => x.FilterType).HasMaxLength(30);
            e.Property(x => x.Placement).HasMaxLength(20);
            e.Property(x => x.DependsOn).HasColumnType("text[]");
            e.Property(x => x.OptionsSourceJson).HasColumnType("jsonb");
            e.Property(x => x.DefaultValueJson).HasColumnType("jsonb");
            e.Property(x => x.MappingsJson).HasColumnType("jsonb");
        });

        builder.Entity<DashboardVersion>(e =>
        {
            e.ToTable("db_dashboard_versions");
            e.HasIndex(x => new { x.DashboardId, x.Version }).IsUnique();
            e.Property(x => x.SnapshotJson).HasColumnType("jsonb");
        });

        builder.Entity<MenuNode>(e =>
        {
            e.ToTable("db_menu_nodes", t => t.HasCheckConstraint("ck_db_menu_nodes_level", "level BETWEEN 1 AND 3"));
            e.HasIndex(x => new { x.TenantId, x.AppId, x.ParentId, x.SortOrder });
            e.Property(x => x.NodeType).HasMaxLength(20);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Icon).HasMaxLength(100);
            e.Property(x => x.Url).HasMaxLength(1000);
        });

        builder.Entity<DashboardAsset>(e =>
        {
            e.ToTable("db_assets");
            e.HasIndex(x => new { x.TenantId, x.Created });
            e.Property(x => x.FileName).HasMaxLength(255);
            e.Property(x => x.ContentType).HasMaxLength(100);
            e.Property(x => x.StorageKey).HasMaxLength(500);
        });

        builder.Entity<AppRole>(e =>
        {
            e.ToTable("db_app_roles");
            e.HasIndex(x => new { x.AppId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.Property(x => x.Code).HasMaxLength(50);
            e.Property(x => x.Name).HasMaxLength(200);
        });

        builder.Entity<AppRoleMember>(e =>
        {
            e.ToTable("db_app_role_members");
            e.HasIndex(x => x.RoleId);
            e.HasIndex(x => new { x.TenantId, x.SubjectType, x.SubjectValue });
            e.Property(x => x.SubjectType).HasMaxLength(20);
            e.Property(x => x.SubjectValue).HasMaxLength(100);
        });

        builder.Entity<AppRolePagePerm>(e =>
        {
            e.ToTable("db_app_role_page_perms");
            e.HasIndex(x => new { x.RoleId, x.MenuNodeId });
            e.Property(x => x.ActionsMode).HasMaxLength(20);
            e.Property(x => x.ActionRulesJson).HasColumnType("jsonb");
        });

        builder.Entity<AppRoleDataPerm>(e =>
        {
            e.ToTable("db_app_role_data_perms");
            e.HasIndex(x => x.RoleId);
            e.Property(x => x.RowConditionJson).HasColumnType("jsonb");
            e.Property(x => x.HiddenFields).HasColumnType("text[]");
        });

        builder.Entity<DynamicForm>(e =>
        {
            e.ToTable("fm_forms");
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.HasIndex(x => x.DatasetId);
            e.Property(x => x.Code).HasMaxLength(100);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.DraftSchemaJson).HasColumnType("jsonb");
            e.Property(x => x.SettingsJson).HasColumnType("jsonb");
        });

        builder.Entity<DynamicFormVersion>(e =>
        {
            e.ToTable("fm_form_versions");
            e.HasIndex(x => new { x.FormId, x.Version }).IsUnique();
            e.Property(x => x.SchemaJson).HasColumnType("jsonb");
            e.Property(x => x.JsonSchemaJson).HasColumnType("jsonb");
        });

        builder.Entity<Skill>(e =>
        {
            e.ToTable("sk_skills");
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("is_deleted = false");
            e.Property(x => x.Code).HasMaxLength(64);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(1024);
            e.Property(x => x.Status).HasMaxLength(20);
        });

        builder.Entity<SkillVersion>(e =>
        {
            e.ToTable("sk_skill_versions");
            e.HasIndex(x => new { x.SkillId, x.Version }).IsUnique();
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.Checksum).HasMaxLength(64);
            e.Property(x => x.FilesJson).HasColumnType("jsonb");
            e.Property(x => x.ParametersJson).HasColumnType("jsonb");
        });

        builder.Entity<SkillAssignment>(e =>
        {
            e.ToTable("sk_skill_assignments");
            e.HasIndex(x => new { x.SkillId, x.TargetType, x.TargetValue }).IsUnique().HasFilter("is_deleted = false");
            e.HasIndex(x => new { x.TenantId, x.TargetType, x.TargetValue });
            e.Property(x => x.TargetType).HasMaxLength(20);
            e.Property(x => x.TargetValue).HasMaxLength(100);
        });

        builder.Entity<SkillCustomization>(e =>
        {
            e.ToTable("sk_skill_customizations");
            e.HasIndex(x => new { x.SkillId, x.ScopeType, x.ScopeValue }).IsUnique().HasFilter("is_deleted = false");
            e.Property(x => x.ScopeType).HasMaxLength(20);
            e.Property(x => x.ScopeValue).HasMaxLength(100);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.ParameterValuesJson).HasColumnType("jsonb");
        });

        builder.Entity<SkillUsageLog>(e =>
        {
            e.ToTable("sk_skill_usage_logs");
            e.HasIndex(x => new { x.SkillId, x.UsedAt });
            e.Property(x => x.Channel).HasMaxLength(20);
        });

        builder.Entity<ConnectorAuthState>(e =>
        {
            e.ToTable("connector_auth_states");
            e.HasIndex(x => x.State).IsUnique();
            e.HasIndex(x => x.TenantId);
            e.HasIndex(x => x.ExpiresAt);
            e.Property(x => x.ConnectorType).HasMaxLength(64);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = new())
    {
        if (authenticatedUser != null)
        {
            ChangeTracker.ApplyTenantId(tenantContext!, authenticatedUser);
            ChangeTracker.ApplyAuditing(authenticatedUser);
        }
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        if (authenticatedUser != null)
        {
            ChangeTracker.ApplyTenantId(tenantContext!, authenticatedUser);
            ChangeTracker.ApplyAuditing(authenticatedUser);
        }
        return base.SaveChanges();
    }
}
