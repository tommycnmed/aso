using AppCore.Application.Features.DashboardStudio;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Features.Mcp;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DataStudio;

namespace AppCore.Application.Tests.Mcp;

public sealed class McpRulesTests
{
    private static readonly Guid SubA = Guid.NewGuid();
    private static readonly Guid SubB = Guid.NewGuid();

    private static ViewerScope Member(Guid? subTenant = null, params string[] departments)
        => new(Guid.NewGuid(), false, subTenant, departments, ["Member"]);

    private static ViewerScope Admin() => new(Guid.NewGuid(), true, null, [], ["TenantAdmin"]);

    private static DataModel Model(string code, string status = ModelStatuses.Published, int? version = 1, Guid? subTenant = null, bool deleted = false)
        => new() { Id = Guid.NewGuid(), Code = code, Name = code, Status = status, PublishedVersion = version, SubTenantId = subTenant, IsDeleted = deleted };

    [Fact]
    public void Member_data_scope_is_restricted_to_own_subtenant_and_departments()
    {
        var scope = McpRules.DataScopeOf(Member(SubA, "MARKETING", "SALES"));

        Assert.Equal(SubA.ToString(), scope.SubTenantId);
        Assert.Equal(["MARKETING", "SALES"], scope.DepartmentCodes);
        Assert.True(scope.HidePii);
        Assert.False(scope.IsAdmin);
    }

    [Fact]
    public void Member_without_departments_gets_empty_list_not_unrestricted()
    {
        var scope = McpRules.DataScopeOf(Member(SubA));

        Assert.NotNull(scope.DepartmentCodes);
        Assert.Empty(scope.DepartmentCodes!);
    }

    [Fact]
    public void Admin_is_unrestricted_but_still_hides_pii_and_gets_viewer_timeout()
    {
        var scope = McpRules.DataScopeOf(Admin());

        Assert.Null(scope.SubTenantId);
        Assert.Null(scope.DepartmentCodes);
        Assert.True(scope.HidePii);
        Assert.False(scope.IsAdmin);
    }

    [Fact]
    public void Only_published_non_deleted_models_are_visible()
    {
        var models = new[]
        {
            Model("ok"),
            Model("draft", ModelStatuses.Draft),
            Model("deprecated", ModelStatuses.Deprecated),
            Model("never_published", version: null),
            Model("deleted", deleted: true),
        }.AsQueryable();

        var visible = McpRules.VisibleModels(models, Member()).Select(m => m.Code).ToList();

        Assert.Equal(["ok"], visible);
    }

    [Fact]
    public void Member_sees_shared_and_own_subtenant_models_only()
    {
        var models = new[] { Model("shared"), Model("a", subTenant: SubA), Model("b", subTenant: SubB) }.AsQueryable();

        var visible = McpRules.VisibleModels(models, Member(SubA)).Select(m => m.Code).OrderBy(c => c).ToList();

        Assert.Equal(["a", "shared"], visible);
    }

    [Fact]
    public void Member_without_subtenant_does_not_see_subtenant_models()
    {
        var models = new[] { Model("shared"), Model("a", subTenant: SubA) }.AsQueryable();

        var visible = McpRules.VisibleModels(models, Member()).Select(m => m.Code).ToList();

        Assert.Equal(["shared"], visible);
    }

    [Fact]
    public void Admin_sees_every_published_model()
    {
        var models = new[] { Model("shared"), Model("a", subTenant: SubA), Model("b", subTenant: SubB) }.AsQueryable();

        Assert.Equal(3, McpRules.VisibleModels(models, Admin()).Count());
    }

    [Theory]
    [InlineData(null, McpRules.DefaultLimit)]
    [InlineData(0, McpRules.DefaultLimit)]
    [InlineData(-5, McpRules.DefaultLimit)]
    [InlineData(50, 50)]
    [InlineData(McpRules.MaxLimit, McpRules.MaxLimit)]
    [InlineData(1_000_000, McpRules.MaxLimit)]
    public void Limit_is_defaulted_and_capped(int? requested, int expected)
    {
        var clamped = McpRules.Clamp(new QuerySpec { Limit = requested });

        Assert.Equal(expected, clamped.Limit);
    }

    [Fact]
    public void Negative_offset_is_dropped_and_other_fields_are_kept()
    {
        var spec = new QuerySpec { Mode = "rows", Offset = -10, Dimensions = [new() { Field = "x" }] };

        var clamped = McpRules.Clamp(spec);

        Assert.Null(clamped.Offset);
        Assert.Equal("rows", clamped.Mode);
        Assert.Single(clamped.Dimensions);
    }
}
