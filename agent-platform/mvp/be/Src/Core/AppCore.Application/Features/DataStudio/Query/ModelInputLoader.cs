using AppCore.Application.Features.DataStudio.Fields;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Interfaces;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.DataStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DataStudio.Query;

public static class ModelInputLoader
{
    public static async Task<ModelCompileInput> LoadAsync(IApplicationUnitOfWork uow, Guid modelId,
        DataModelDefinition definition, int? version, CancellationToken ct,
        string storageMode = AppCore.Domain.Constants.StorageModes.Virtual, string? physicalTable = null)
    {
        var datasetIds = definition.Sources
            .Where(s => string.IsNullOrWhiteSpace(s.Kind) || s.Kind == ModelSourceKinds.Dataset)
            .Select(s => s.DatasetId)
            .Distinct()
            .ToList();

        var existing = await uow.Repository<DataDataset>()
            .GetQueryable(x => datasetIds.Contains(x.Id) && !x.IsDeleted)
            .Select(x => x.Id)
            .ToListAsync(ct);

        var fields = await uow.Repository<DatasetField>()
            .GetQueryable(x => existing.Contains(x.DatasetId) && !x.IsDeleted)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);

        var metrics = await uow.Repository<Metric>()
            .GetQueryable(x => (x.ModelId == modelId || x.ModelId == null) && x.Status == "active" && !x.IsDeleted)
            .ToListAsync(ct);

        return new ModelCompileInput
        {
            Definition = definition,
            DatasetFields = existing.ToDictionary(
                id => id,
                id => (IReadOnlyList<DatasetFieldInfo>)fields.Where(f => f.DatasetId == id).Select(DatasetFieldRules.ToInfo).ToList()),
            Metrics = metrics
                .OrderBy(m => m.ModelId is null ? 1 : 0)
                .Select(m => new MetricInfo { Code = m.Code, Label = m.Label, Expression = m.Expression, Format = m.Format })
                .ToList(),
            ModelVersion = version,
            StorageMode = storageMode,
            PhysicalTable = physicalTable,
        };
    }
}
