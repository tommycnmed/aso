using AppCore.Application.Features.DataStudio.Query;
using AppCore.Domain.Constants;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AppCore.Application.Features.DashboardStudio.Dashboards;

public static class PivotTable
{
    public const int MaxColumns = 100;

    public static TabularResult Transform(TabularResult result, int rowDimensionCount)
    {
        if (result.Columns.Count == 0)
            return result;

        var rowDims = Math.Clamp(rowDimensionCount, 1, result.Columns.Count);
        var breakdownIndex = rowDims;
        var measureIndexes = result.Columns
            .Select((column, index) => (column, index))
            .Where(x => x.column.Role == FieldRoles.Measure)
            .Select(x => x.index)
            .ToList();
        if (breakdownIndex >= result.Columns.Count
            || result.Columns[breakdownIndex].Role == FieldRoles.Measure
            || measureIndexes.Count == 0)
            return result;

        var pivotValues = new List<string>();
        foreach (var row in result.Rows)
        {
            var value = DashboardItemData.LabelOf(row[breakdownIndex]);
            if (!pivotValues.Contains(value))
                pivotValues.Add(value);
        }

        var maxPivotValues = Math.Max(1, (MaxColumns - rowDims) / measureIndexes.Count);
        var truncated = pivotValues.Count > maxPivotValues;
        if (truncated)
            pivotValues = pivotValues.Take(maxPivotValues).ToList();

        var columns = new List<TabularColumn>(result.Columns.Take(rowDims));
        foreach (var value in pivotValues)
        {
            foreach (var measureIndex in measureIndexes)
            {
                var source = result.Columns[measureIndex];
                columns.Add(source with
                {
                    Key = $"{value}__{source.Key}",
                    Label = measureIndexes.Count > 1 ? $"{value} · {source.Label}" : value,
                });
            }
        }

        var rows = new List<object?[]>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in result.Rows)
        {
            var key = string.Join('\u001f', row.Take(rowDims).Select(DashboardItemData.LabelOf));
            if (!index.TryGetValue(key, out var at))
            {
                at = rows.Count;
                index[key] = at;
                var output = new object?[rowDims + pivotValues.Count * measureIndexes.Count];
                for (var i = 0; i < rowDims; i++)
                    output[i] = row[i];
                rows.Add(output);
            }

            var pivotIndex = pivotValues.IndexOf(DashboardItemData.LabelOf(row[breakdownIndex]));
            if (pivotIndex < 0)
                continue;

            for (var k = 0; k < measureIndexes.Count; k++)
                rows[at][rowDims + pivotIndex * measureIndexes.Count + k] = row[measureIndexes[k]];
        }

        return result with
        {
            Columns = columns,
            Rows = rows,
            Meta = result.Meta with { Truncated = result.Meta.Truncated || truncated },
        };
    }
}
