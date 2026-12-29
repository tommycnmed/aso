using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;

namespace AppCore.Application.Tests.DataStudio;

public class MaterializedModelTests
{
    private static readonly Guid OrdersId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly QueryExecutionContext Ctx = new()
    {
        TenantId = "tenant-1",
        Today = new DateOnly(2026, 10, 21),
    };

    private static readonly DataModelDefinition Definition = new()
    {
        Sources = [new() { Alias = "o", DatasetId = OrdersId }],
        Output =
        [
            new() { Key = "o.created_at", Role = "time" },
            new() { Key = "o.shop_name", Role = "dimension" },
            new() { Key = "o.sub_tenant_id", Role = "dimension" },
            new() { Key = "o.department", Role = "dimension" },
            new() { Key = "o.amount", Role = "measure", DefaultAgg = "sum" },
        ],
        RowSecurity = new() { SubTenantField = "o.sub_tenant_id", DepartmentField = "o.department" },
    };

    private static ModelCompileInput Input() => new()
    {
        Definition = Definition,
        DatasetFields = new Dictionary<Guid, IReadOnlyList<DatasetFieldInfo>>
        {
            [OrdersId] =
            [
                new() { Key = "created_at", JsonPath = "created_at", Label = "Ngày", DataType = "datetime", DateFormat = "epoch_ms" },
                new() { Key = "shop_name", JsonPath = "shop", Label = "Shop", DataType = "text" },
                new() { Key = "sub_tenant_id", JsonPath = "sub_tenant_id", Label = "Công ty con", DataType = "text" },
                new() { Key = "department", JsonPath = "department", Label = "Phòng ban", DataType = "text" },
                new() { Key = "amount", JsonPath = "amount", Label = "Doanh thu", DataType = "money", Locale = "vi" },
            ],
        },
        ModelVersion = 3,
    };

    [Fact]
    public void Rls_extra_fields_giu_thu_tu_co_dinh_cong_ty_con_phong_ban()
    {
        var fields = ModelBaseBuilder.RlsExtraFields(Definition);
        Assert.Equal(new string?[] { "o.sub_tenant_id", "o.department" }, fields.ToArray());

        var onlyDepartment = ModelBaseBuilder.RlsExtraFields(new DataModelDefinition
        {
            RowSecurity = new() { DepartmentField = "o.department" },
        });
        Assert.Equal(new string?[] { null, "o.department" }, onlyDepartment.ToArray());

        Assert.Empty(ModelBaseBuilder.RlsExtraFields(new DataModelDefinition()));
    }

    [Fact]
    public void Base_virtual_co_them_cot_rls_de_ghi_vao_bang_vat_ly()
    {
        var bag = new SqlParameterBag();
        var model = ModelBaseBuilder.Build(Input(), Ctx, bag, extraFields: ModelBaseBuilder.RlsExtraFields(Definition));

        Assert.Contains("AS \"__rls0\"", model.Sql);
        Assert.Contains("AS \"__rls1\"", model.Sql);
        Assert.Contains("FROM raw_ingest_records AS \"s_o\"", model.Sql);
    }

    [Fact]
    public void Model_materialized_doc_bang_mart_va_ap_rls_theo_cot_phu()
    {
        var input = Input() with
        {
            StorageMode = StorageModes.Materialized,
            PhysicalTable = "mart.m_111111111111_v3",
        };
        var ctx = Ctx with { SubTenantId = "st-A", DepartmentCodes = ["MARKETING", "FINANCE_ACCOUNTING"] };
        var spec = new QuerySpec { Measures = [new() { Field = "o.amount" }] };

        var query = ModelQueryCompiler.Compile(input, spec, ctx);
        var sql = query.Main.Sql;

        Assert.Contains("FROM \"mart\".\"m_111111111111_v3\" AS m", sql);
        Assert.DoesNotContain("raw_ingest_records", sql);
        Assert.Contains("m.\"__rls0\"::text", sql);
        Assert.Contains("m.\"__rls1\"::text", sql);

        Assert.Contains(query.Main.Parameters, p => Equals(p.Value, "st-A"));
        Assert.Contains(query.Main.Parameters, p => p.Value is string[] { Length: 2 });
    }

    [Fact]
    public void Chua_co_bang_vat_ly_thi_van_chay_virtual()
    {
        var input = Input() with { StorageMode = StorageModes.Materialized, PhysicalTable = null };
        var query = ModelQueryCompiler.Compile(input, new QuerySpec { Measures = [new() { Field = "o.amount" }] }, Ctx);
        Assert.Contains("FROM raw_ingest_records", query.Main.Sql);
    }
}
