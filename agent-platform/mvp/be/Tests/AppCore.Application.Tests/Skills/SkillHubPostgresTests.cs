using AppCore.Application.Features.Skills;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Tests.DashboardStudio;
using AppCore.Application.Tests.DataStudio;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.Skills;
using AppCore.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace AppCore.Application.Tests.Skills;

public sealed class SkillHubPostgresTests : IAsyncLifetime
{
    private sealed class FakeTenant(string tenantId) : ITenantContext
    {
        public string? TenantId { get; private set; } = tenantId;
        public string? TenantCode => "IT";
        public void SetTenant(string? tenantId, string? tenantCode) => TenantId = tenantId;
        public void Clear() => TenantId = null;
    }

    private sealed class FakeUser : IAuthenticatedUserService
    {
        public List<string> Roles { get; set; } = ["TenantAdmin"];
        public string UserId { get; } = Guid.NewGuid().ToString();
        public string UserName => "skill-test";
        public Task<List<string>> GetUserRoles() => Task.FromResult(Roles.ToList());
    }

    private readonly string _tenant = "skill-" + Guid.NewGuid().ToString("N")[..12];
    private ApplicationDbContext _db = null!;
    private ApplicationUnitOfWork _uow = null!;
    private FakeUser _auth = null!;
    private IUserService _users = null!;
    private DashboardStudioFlowPostgresTests.UserServiceProxy _proxy = null!;

    public Task InitializeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return Task.CompletedTask;
        var tenant = new FakeTenant(_tenant);
        _auth = new FakeUser();
        _users = DispatchProxy.Create<IUserService, DashboardStudioFlowPostgresTests.UserServiceProxy>();
        _proxy = (DashboardStudioFlowPostgresTests.UserServiceProxy)(object)_users;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(PostgresFactAttribute.ConnectionString).UseSnakeCaseNamingConvention().Options;
        _db = new ApplicationDbContext(options, _auth, tenant);
        _uow = new ApplicationUnitOfWork(_db, tenant);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (PostgresFactAttribute.ConnectionString is null)
            return;
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        foreach (var table in new[] { "sk_skill_usage_logs", "sk_skill_customizations", "sk_skill_assignments", "sk_skill_versions", "sk_skills" })
        {
            await using var cmd = new NpgsqlCommand($"DELETE FROM {table} WHERE tenant_id = @t", connection);
            cmd.Parameters.AddWithValue("t", _tenant);
            await cmd.ExecuteNonQueryAsync();
        }
        await _db.DisposeAsync();
    }

    private static T Ok<T>(BaseResult<T> result)
    {
        Assert.True(result.Success, string.Join("; ", result.Errors?.Select(e => e.Description) ?? []));
        return result.Data;
    }

    private static string Fail<T>(BaseResult<T> result)
    {
        Assert.False(result.Success);
        return string.Join(" ", result.Errors.Select(e => e.Description));
    }

    private const string Params = """
        [{"key":"company_name","label":"Tên công ty","default":"Công ty"},
         {"key":"focus","label":"Trọng tâm","default":"doanh thu"}]
        """;

    private static Dictionary<string, string> Package(string body, string? extraRef = null) => new()
    {
        ["SKILL.md"] = $"---\nname: bao-cao-tuan\ndescription: Lập báo cáo tuần. Dùng khi cần báo cáo tuần.\n---\n# Báo cáo tuần\n\n{body}\n",
        ["parameters.json"] = Params,
        ["references/mau.md"] = extraRef ?? "Mẫu cho {{company_name}}",
    };

    private async Task<SkillImportResultDto> ImportAsync(Dictionary<string, string> files, Guid? skillId = null, string? changelog = null)
        => Ok(await new ImportSkillHandler(_uow).Handle(new ImportSkillCommand { Files = files, SkillId = skillId, Changelog = changelog }, default));

    private async Task PublishAsync(Guid skillId, int version)
        => Ok(await new PublishSkillVersionHandler(_uow).Handle(new PublishSkillVersionCommand(skillId, version), default));

    private async Task AssignAsync(Guid skillId, params SkillAssignmentDto[] assignments)
        => Ok(await new SaveSkillAssignmentsHandler(_uow).Handle(new SaveSkillAssignmentsCommand { SkillId = skillId, Assignments = [.. assignments] }, default));

    private static SkillAssignmentDto To(string type, string value = "", bool enabled = true, int? pin = null)
        => new() { TargetType = type, TargetValue = value, Enabled = enabled, PinnedVersion = pin };

    private void Act(string role, string? department = null, string userRole = "Member", Guid? id = null, Guid? subTenant = null)
    {
        _auth.Roles = [role];
        _proxy.Current = new User
        {
            Id = id ?? Guid.NewGuid(), Email = "u@x", FullName = "U", DepartmentCode = department, Role = userRole, SubTenantId = subTenant,
        };
    }

    private async Task<List<MySkillDto>> MineAsync()
        => Ok(await new ListMySkillsHandler(_users, _auth, _uow).Handle(new ListMySkillsQuery(), default));

    private async Task<BaseResult<MySkillContentDto>> OpenAsync(string code = "bao-cao-tuan")
        => await new GetMySkillHandler(_users, _auth, _uow).Handle(new GetMySkillQuery(code, "mcp"), default);

    private Task<BaseResult<SkillCustomizationDto>> CustomizeAsync(Guid skillId, string type, string value,
        Dictionary<string, string>? values = null, string? extra = null)
        => new UpsertSkillCustomizationHandler(_users, _auth, _uow).Handle(new UpsertSkillCustomizationCommand
        {
            SkillId = skillId, ScopeType = type, ScopeValue = value, ParameterValues = values ?? [], ExtraInstructions = extra,
        }, default);

    [PostgresFact]
    public async Task Version_lifecycle_draft_overwrite_and_immutable_published()
    {
        Act("TenantAdmin");

        var first = await ImportAsync(Package("v1"), changelog: "bản đầu");
        Assert.True(first.CreatedSkill);
        Assert.Equal(1, first.Version);
        Assert.Equal("Báo cáo tuần", first.Skill.Name);
        var id = first.Skill.Id;

        var again = await ImportAsync(Package("v1 sửa"), id);
        Assert.True(again.ReplacedDraft);
        Assert.Equal(1, again.Version);

        await AssignAsync(id, To("tenant"));
        await PublishAsync(id, 1);
        Assert.Contains("đã được xuất bản", Fail(await new PublishSkillVersionHandler(_uow).Handle(new PublishSkillVersionCommand(id, 1), default)));

        Assert.Contains("giống hệt", Fail(await new ImportSkillHandler(_uow).Handle(new ImportSkillCommand { Files = Package("v1 sửa") }, default)));
        var second = await ImportAsync(Package("v2"));
        Assert.Equal(2, second.Version);
        Assert.False(second.CreatedSkill);
        var v1 = Ok(await new GetSkillVersionHandler(_uow).Handle(new GetSkillVersionQuery(id, 1), default));
        Assert.Contains("v1 sửa", v1.SkillMd);
        Assert.Equal("published", v1.Status);

        var diff = Ok(await new DiffSkillVersionsHandler(_uow).Handle(new DiffSkillVersionsQuery(id, 1, 2), default));
        Assert.Equal(["SKILL.md"], diff.Modified);
        Assert.Empty(diff.Added);

        var other = Package("x");
        other["SKILL.md"] = other["SKILL.md"].Replace("name: bao-cao-tuan", "name: khac");
        Assert.Contains("trùng mã", Fail(await new ImportSkillHandler(_uow).Handle(new ImportSkillCommand { Files = other, SkillId = id }, default)));
    }

    [PostgresFact]
    public async Task Skill_reaches_only_assigned_departments_and_only_when_published()
    {
        Act("TenantAdmin");
        var skill = (await ImportAsync(Package("nội dung"))).Skill;
        await AssignAsync(skill.Id, To("department", "marketing"));

        Act("TenantUser", "MARKETING");
        Assert.Empty(await MineAsync());

        Act("TenantAdmin");
        await PublishAsync(skill.Id, 1);

        Act("TenantUser", "MARKETING");
        Assert.Equal("bao-cao-tuan", (await MineAsync()).Single().Code);
        Act("TenantUser", "SALES_CS");
        Assert.Empty(await MineAsync());
        Assert.Contains("chưa được gán", Fail(await OpenAsync()));

        var multi = Guid.NewGuid();
        Act("TenantUser", "SALES_CS", id: multi);
        await _uow.Repository<UserDepartmentMembership>().AddAsync(new UserDepartmentMembership { Id = Guid.NewGuid(), UserId = multi, DepartmentCode = "MARKETING" });
        await _uow.SaveChangesAsync();
        Assert.Single(await MineAsync());
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM user_department_memberships WHERE user_id = {0}", multi);

        Act("TenantAdmin");
        Ok(await new SetSkillStatusHandler(_uow).Handle(new SetSkillStatusCommand(skill.Id, "archived"), default));
        Act("TenantUser", "MARKETING");
        Assert.Empty(await MineAsync());
    }

    [PostgresFact]
    public async Task Overlay_layers_tenant_then_department_and_requires_approval_for_managers()
    {
        Act("TenantAdmin");
        var skill = (await ImportAsync(Package("Báo cáo cho {{company_name}} tập trung {{focus}}."))).Skill;
        await AssignAsync(skill.Id, To("tenant"));
        await PublishAsync(skill.Id, 1);

        Assert.Equal("approved", Ok(await CustomizeAsync(skill.Id, "tenant", "",
            new() { ["company_name"] = "CN MED" }, "Luôn viết bằng tiếng Việt.")).Status);
        Act("TenantUser", "SALES_CS");
        var sales = Ok(await OpenAsync());
        Assert.Contains("Báo cáo cho CN MED tập trung doanh thu.", sales.SkillMd);
        Assert.Contains("Luôn viết bằng tiếng Việt.", sales.SkillMd);
        Assert.True(sales.Customized);

        var manager = Guid.NewGuid();
        Act("TenantUser", "MARKETING", "DepartmentManager", manager);
        var pending = Ok(await CustomizeAsync(skill.Id, "department", "MARKETING", new() { ["focus"] = "chi phí quảng cáo" }, "Thêm ROAS theo kênh."));
        Assert.Equal("pending", pending.Status);
        Assert.Contains("CN MED tập trung doanh thu", Ok(await OpenAsync()).SkillMd);
        Assert.Contains("không có quyền", Fail(await CustomizeAsync(skill.Id, "department", "SALES_CS")));
        Assert.Contains("không có quyền", Fail(await CustomizeAsync(skill.Id, "tenant", "")));
        Assert.Contains("chưa được skill khai báo", Fail(await CustomizeAsync(skill.Id, "department", "MARKETING", new() { ["hack"] = "x" })));
        Act("TenantUser", "MARKETING", "Member");
        Assert.Contains("không có quyền", Fail(await CustomizeAsync(skill.Id, "department", "MARKETING")));

        Act("TenantAdmin");
        Ok(await new ReviewSkillCustomizationHandler(_uow, _auth).Handle(new ReviewSkillCustomizationCommand { Id = pending.Id, Approve = true }, default));
        Act("TenantUser", "MARKETING");
        var marketing = Ok(await OpenAsync());
        Assert.Contains("Báo cáo cho CN MED tập trung chi phí quảng cáo.", marketing.SkillMd);
        Assert.Contains("Hướng dẫn bổ sung — công ty", marketing.SkillMd);
        Assert.Contains("Hướng dẫn bổ sung — phòng", marketing.SkillMd);
        Assert.True(marketing.SkillMd.IndexOf("— công ty", StringComparison.Ordinal) < marketing.SkillMd.IndexOf("— phòng", StringComparison.Ordinal));
        Act("TenantUser", "SALES_CS");
        Assert.Contains("tập trung doanh thu", Ok(await OpenAsync()).SkillMd);

        Act("TenantUser", "MARKETING", "DepartmentManager", manager);
        var edited = Ok(await CustomizeAsync(skill.Id, "department", "MARKETING", new() { ["focus"] = "lợi nhuận" }));
        Assert.Equal("pending", edited.Status);
        var whilePending = Ok(await OpenAsync()).SkillMd;
        Assert.Contains("tập trung doanh thu", whilePending);
        Assert.DoesNotContain("lợi nhuận", whilePending);
        Assert.DoesNotContain("chi phí quảng cáo", whilePending);
        Act("TenantAdmin");
        Assert.Contains("lý do", Fail(await new ReviewSkillCustomizationHandler(_uow, _auth)
            .Handle(new ReviewSkillCustomizationCommand { Id = edited.Id, Approve = false }, default)));
        Ok(await new ReviewSkillCustomizationHandler(_uow, _auth)
            .Handle(new ReviewSkillCustomizationCommand { Id = edited.Id, Approve = true }, default));
        Act("TenantUser", "MARKETING");
        Assert.Contains("tập trung lợi nhuận", Ok(await OpenAsync()).SkillMd);

        Act("TenantAdmin");
        Assert.True((await new DeleteSkillCustomizationHandler(_uow).Handle(new DeleteSkillCustomizationCommand(edited.Id), default)).Success);
        Act("TenantUser", "MARKETING");
        var afterDelete = Ok(await OpenAsync()).SkillMd;
        Assert.Contains("CN MED tập trung doanh thu", afterDelete);
        Assert.DoesNotContain("Hướng dẫn bổ sung — phòng", afterDelete);
    }

    [PostgresFact]
    public async Task Most_specific_assignment_wins_and_pinning_survives_new_versions()
    {
        Act("TenantAdmin");
        var skill = (await ImportAsync(Package("bản một"))).Skill;
        await AssignAsync(skill.Id, To("tenant"));
        await PublishAsync(skill.Id, 1);
        await ImportAsync(Package("bản hai"));
        await PublishAsync(skill.Id, 2);

        var vip = Guid.NewGuid();
        await AssignAsync(skill.Id,
            To("tenant", pin: 1),
            To("department", "MARKETING"),
            To("user", vip.ToString(), enabled: false));

        Act("TenantUser", "SALES_CS");
        Assert.Contains("bản một", Ok(await OpenAsync()).SkillMd);
        Assert.Equal(1, (await MineAsync()).Single().Version);

        Act("TenantUser", "MARKETING");
        Assert.Contains("bản hai", Ok(await OpenAsync()).SkillMd);

        Act("TenantUser", "MARKETING", id: vip);
        Assert.Empty(await MineAsync());

        Act("TenantAdmin");
        await ImportAsync(Package("bản ba"));
        Assert.Contains("chưa được xuất bản", Fail(await new SaveSkillAssignmentsHandler(_uow)
            .Handle(new SaveSkillAssignmentsCommand { SkillId = skill.Id, Assignments = [To("tenant", pin: 3)] }, default)));
        Assert.Contains("bị trùng", Fail(await new SaveSkillAssignmentsHandler(_uow)
            .Handle(new SaveSkillAssignmentsCommand { SkillId = skill.Id, Assignments = [To("tenant"), To("tenant")] }, default)));
        Assert.Contains("không hợp lệ", Fail(await new SaveSkillAssignmentsHandler(_uow)
            .Handle(new SaveSkillAssignmentsCommand { SkillId = skill.Id, Assignments = [To("department", "KHONG_CO")] }, default)));
    }

    [PostgresFact]
    public async Task Files_export_and_usage_log_follow_the_effective_skill()
    {
        Act("TenantAdmin");
        var skill = (await ImportAsync(Package("Dành cho {{company_name}}."))).Skill;
        await AssignAsync(skill.Id, To("tenant"));
        await PublishAsync(skill.Id, 1);
        Ok(await CustomizeAsync(skill.Id, "tenant", "", new() { ["company_name"] = "CN MED" }));

        var viewer = Guid.NewGuid();
        Act("TenantUser", "SALES_CS", id: viewer);

        var file = Ok(await new GetMySkillFileHandler(_users, _auth, _uow).Handle(new GetMySkillFileQuery("bao-cao-tuan", "references/mau.md"), default));
        Assert.Equal("Mẫu cho CN MED", file.Content);
        Assert.Contains("CN MED", Ok(await new GetMySkillFileHandler(_users, _auth, _uow)
            .Handle(new GetMySkillFileQuery("bao-cao-tuan", "SKILL.md"), default)).Content);
        Assert.Contains("không hợp lệ", Fail(await new GetMySkillFileHandler(_users, _auth, _uow).Handle(new GetMySkillFileQuery("bao-cao-tuan", "../x.md"), default)));
        Assert.Contains("không có file", Fail(await new GetMySkillFileHandler(_users, _auth, _uow).Handle(new GetMySkillFileQuery("bao-cao-tuan", "nope.md"), default)));
        Assert.Contains("chưa được gán", Fail(await new GetMySkillFileHandler(_users, _auth, _uow).Handle(new GetMySkillFileQuery("khong-co", "SKILL.md"), default)));

        var export = Ok(await new ExportMySkillHandler(_users, _auth, _uow).Handle(new ExportMySkillQuery("bao-cao-tuan"), default));
        Assert.Equal("bao-cao-tuan.zip", export.FileName);
        using var zip = new ZipArchive(new MemoryStream(export.Content));
        Assert.Equal(new[] { "bao-cao-tuan/SKILL.md", "bao-cao-tuan/parameters.json", "bao-cao-tuan/references/mau.md" }.Order(),
            zip.Entries.Select(e => e.FullName).Order());
        using var reader = new StreamReader(zip.GetEntry("bao-cao-tuan/SKILL.md")!.Open(), Encoding.UTF8);
        Assert.Contains("CN MED", reader.ReadToEnd());

        Ok(await OpenAsync());
        var channels = await _db.Database.SqlQueryRaw<string>(
            "SELECT channel AS \"Value\" FROM sk_skill_usage_logs WHERE tenant_id = {0} AND user_id = {1} ORDER BY channel", _tenant, viewer).ToListAsync();
        Assert.Equal(["export", "mcp"], channels);
    }

    [PostgresFact]
    public async Task Skill_must_be_assigned_before_it_can_be_published()
    {
        Act("TenantAdmin");
        var skill = (await ImportAsync(Package("nội dung"))).Skill;
        Task<BaseResult<SkillDetailDto>> Publish() => new PublishSkillVersionHandler(_uow).Handle(new PublishSkillVersionCommand(skill.Id, 1), default);
        Task<BaseResult<SkillDetailDto>> Enable() => new SetSkillStatusHandler(_uow).Handle(new SetSkillStatusCommand(skill.Id, "published"), default);
        Task<BaseResult<List<SkillAssignmentDto>>> Save(params SkillAssignmentDto[] a)
            => new SaveSkillAssignmentsHandler(_uow).Handle(new SaveSkillAssignmentsCommand { SkillId = skill.Id, Assignments = [.. a] }, default);

        Assert.Contains("Gán skill", Fail(await Publish()));
        await AssignAsync(skill.Id, To("department", "MARKETING", enabled: false));
        Assert.Contains("Gán skill", Fail(await Publish()));
        var stillDraft = Ok(await new GetSkillHandler(_uow).Handle(new GetSkillQuery(skill.Id), default));
        Assert.Equal("draft", stillDraft.Status);
        Assert.Null(stillDraft.PublishedVersion);

        Ok(await Save());
        await AssignAsync(skill.Id, To("department", "MARKETING"));
        await PublishAsync(skill.Id, 1);

        Assert.Contains("tắt skill trước", Fail(await Save()));
        Assert.Contains("tắt skill trước", Fail(await Save(To("department", "MARKETING", enabled: false))));

        Ok(await new SetSkillStatusHandler(_uow).Handle(new SetSkillStatusCommand(skill.Id, "archived"), default));
        Ok(await Save());
        Assert.Contains("Gán skill", Fail(await Enable()));
        await AssignAsync(skill.Id, To("tenant"));
        Assert.Equal("published", Ok(await Enable()).Status);
    }

    [PostgresFact]
    public async Task Skill_can_be_turned_off_then_deleted_and_its_code_reused()
    {
        Act("TenantAdmin");
        var skill = (await ImportAsync(Package("nội dung"))).Skill;
        await AssignAsync(skill.Id, To("department", "MARKETING"));
        await PublishAsync(skill.Id, 1);
        Ok(await CustomizeAsync(skill.Id, "tenant", "", new() { ["company_name"] = "CN MED" }));
        Task<BaseResult> Delete() => new DeleteSkillHandler(_uow, _auth).Handle(new DeleteSkillCommand(skill.Id), default);

        Assert.Contains("tắt skill trước", string.Join(" ", (await Delete()).Errors.Select(e => e.Description)));
        Ok(await new SetSkillStatusHandler(_uow).Handle(new SetSkillStatusCommand(skill.Id, "archived"), default));
        Act("TenantUser", "MARKETING");
        Assert.Empty(await MineAsync());

        Act("TenantAdmin");
        Assert.True((await Delete()).Success);
        Assert.DoesNotContain(Ok(await new ListSkillsHandler(_uow).Handle(new ListSkillsQuery(), default)), s => s.Id == skill.Id);
        Assert.False((await new GetSkillHandler(_uow).Handle(new GetSkillQuery(skill.Id), default)).Success);
        Assert.False((await Delete()).Success);
        foreach (var table in new[] { "sk_skill_versions", "sk_skill_assignments", "sk_skill_customizations" })
        {
            var alive = await _db.Database.SqlQueryRaw<int>(
                $"SELECT count(*)::int AS \"Value\" FROM {table} WHERE skill_id = {{0}} AND is_deleted = false", skill.Id).SingleAsync();
            Assert.Equal(0, alive);
        }
        Act("TenantUser", "MARKETING");
        Assert.Empty(await MineAsync());

        Act("TenantAdmin");
        var again = await ImportAsync(Package("nội dung mới"));
        Assert.True(again.CreatedSkill);
        Assert.NotEqual(skill.Id, again.Skill.Id);
        Assert.Equal(1, again.Version);
    }

    [PostgresFact]
    public async Task Admin_preview_renders_any_scope_and_unfinished_packages_are_blocked()
    {
        Act("TenantAdmin");
        var skill = (await ImportAsync(Package("Cho {{company_name}} / {{focus}}"))).Skill;
        Ok(await CustomizeAsync(skill.Id, "department", "MARKETING", new() { ["focus"] = "ads" }));

        var marketing = Ok(await new PreviewSkillHandler(_uow).Handle(new PreviewSkillQuery { SkillId = skill.Id, DepartmentCodes = ["marketing"] }, default));
        Assert.Contains("Cho Công ty / ads", marketing.SkillMd);
        var sales = Ok(await new PreviewSkillHandler(_uow).Handle(new PreviewSkillQuery { SkillId = skill.Id, DepartmentCodes = ["SALES_CS"] }, default));
        Assert.Contains("Cho Công ty / doanh thu", sales.SkillMd);
        Assert.Contains("không hợp lệ", Fail(await new PreviewSkillHandler(_uow).Handle(new PreviewSkillQuery { SkillId = skill.Id, DepartmentCodes = ["KHONG_CO"] }, default)));

        Assert.Contains("xuất bản ít nhất một phiên bản", Fail(await new SetSkillStatusHandler(_uow).Handle(new SetSkillStatusCommand(skill.Id, "published"), default)));
        Assert.Contains("published hoặc archived", Fail(await new SetSkillStatusHandler(_uow).Handle(new SetSkillStatusCommand(skill.Id, "draft"), default)));

        var bad = Package("x", extraRef: "key: AKIAIOSFODNN7EXAMPLE");
        bad["SKILL.md"] = bad["SKILL.md"].Replace("bao-cao-tuan", "co-secret");
        Assert.Contains("bí mật", Fail(await new ImportSkillHandler(_uow).Handle(new ImportSkillCommand { Files = bad }, default)));
        Assert.DoesNotContain(Ok(await new ListSkillsHandler(_uow).Handle(new ListSkillsQuery(), default)), s => s.Code == "co-secret");
    }
}
