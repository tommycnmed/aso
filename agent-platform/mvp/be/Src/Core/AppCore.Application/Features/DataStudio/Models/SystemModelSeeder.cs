using AppCore.Application.Features.DataStudio.Expressions;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DataStudio.Models;

public sealed record SystemModelSeedResult(int Created, int Skipped, IReadOnlyList<string> Issues);

public static class SystemModelSeeder
{
    public static async Task<SystemModelSeedResult> EnsureAsync(IApplicationUnitOfWork uow, string tenantId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
            throw new ArgumentException("Thiếu tenant để tạo model hệ thống.", nameof(tenantId));

        var created = 0;
        var skipped = 0;
        var issues = new List<string>();
        var models = uow.Repository<DataModel>();

        foreach (var spec in SystemModelCatalog.All)
        {
            var existing = await models.GetQueryable(x => x.Code == spec.Code && !x.IsDeleted).FirstOrDefaultAsync(ct);
            if (existing is not null)
            {
                if (!existing.IsSystem)
                {
                    issues.Add($"Mã '{spec.Code}' đã được model do người dùng tạo dùng — bỏ qua model hệ thống {spec.Name}.");
                }
                else
                {
                    skipped++;
                }
                continue;
            }

            ModelBase meta;
            try
            {
                var input = await ModelInputLoader.LoadAsync(uow, Guid.Empty, spec.Definition, null, ct);
                meta = ModelBaseBuilder.Build(input, ModelQueryService.CreateContext(tenantId), new SqlParameterBag());
            }
            catch (QueryCompileException ex)
            {
                issues.Add($"Không dựng được model '{spec.Code}': {ex.Message}");
                continue;
            }

            var model = new DataModel
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Code = spec.Code,
                Name = spec.Name,
                Description = spec.Description,
                Status = ModelStatuses.Published,
                DraftDefinitionJson = spec.Definition.ToJson(),
                StorageMode = StorageModes.Virtual,
                IsSystem = true,
                PublishedVersion = 1,
            };
            await models.AddAsync(model, ct);

            await uow.Repository<DataModelVersion>().AddAsync(new DataModelVersion
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ModelId = model.Id,
                Version = 1,
                DefinitionJson = spec.Definition.ToJson(),
                CompiledSql = meta.Sql,
                PublishedAt = DateTimeOffset.UtcNow,
                ChangeNote = "Model hệ thống (seed)",
            }, ct);

            await uow.Repository<DataModelField>().AddRangeAsync(meta.Ordered.Select((column, index) => new DataModelField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ModelId = model.Id,
                Version = 1,
                Key = column.Key,
                Label = column.Label,
                DataType = column.DataType,
                DisplayType = column.DisplayType,
                Role = column.Role,
                DefaultAgg = column.DefaultAgg,
                Format = column.Format,
                SemanticTag = column.SemanticTag,
                IsHidden = column.Hidden,
                IsPii = column.IsPii,
                SortOrder = index,
            }).ToList(), ct);

            var metrics = uow.Repository<Metric>();
            foreach (var metric in spec.Metrics)
            {
                if (await metrics.GetQueryable(x => x.ModelId == model.Id && x.Code == metric.Code && !x.IsDeleted).AnyAsync(ct))
                    continue;
                await metrics.AddAsync(new Metric
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ModelId = model.Id,
                    Code = metric.Code,
                    Label = metric.Label,
                    Expression = metric.Expression,
                    Format = metric.Format,
                    Status = "active",
                }, ct);
            }

            await uow.SaveChangesAsync();
            created++;
        }

        return new SystemModelSeedResult(created, skipped, issues);
    }

    public static async Task<List<(Guid Id, string Code)>> LoadTenantsAsync(IMasterUnitOfWork master, CancellationToken ct = default)
    {
        var tenants = await master.Repository<AppCore.Domain.Entities.Masters.Tenant>()
            .GetQueryable(x => !x.IsDeleted)
            .Select(x => new { x.Id, x.Code })
            .ToListAsync(ct);
        return tenants.Select(x => (x.Id, x.Code)).ToList();
    }

    public static string Describe(Exception ex) => ex switch
    {
        QueryCompileException compile => compile.Message,
        JsonException json => $"Định nghĩa JSON không đọc được: {json.Message}",
        _ => ex.Message,
    };
}
