using AppCore.Application.Features.DataStudio.Query;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace AppCore.Application.Features.DashboardStudio.AiCommentary;

public static class AiCommentaryQueryBuilder
{
    public const int MaxCurrentRows = 60;

    public const int MaxHistoryRows = 500;

    public const string RowCountKey = "so_dong";

    public static QuerySpec Current(QuerySpec spec, string timeField, CommentaryPeriod period)
        => spec with
        {
            Filters = [.. WithoutTime(spec, timeField), Between(timeField, period.From, period.To)],
            Limit = Math.Min(spec.Limit ?? MaxCurrentRows, MaxCurrentRows),
            Offset = null,
        };

    public static QuerySpec History(QuerySpec spec, string timeField, CommentaryPeriod period, int breakdownTop)
    {
        var measures = spec.Measures.Count > 0
            ? spec.Measures
            : [new QueryMeasure { Field = timeField, Agg = "count", Key = RowCountKey }];

        var groupField = spec.Breakdown?.Field
            ?? spec.Dimensions.FirstOrDefault(d => d.Field != timeField && string.IsNullOrEmpty(d.Grain))?.Field;
        var breakdown = breakdownTop > 0 && groupField is not null && groupField != timeField
            ? new QueryBreakdown { Field = groupField, Top = breakdownTop, OthersLabel = spec.Breakdown?.OthersLabel ?? "Khác" }
            : null;

        var periods = PeriodCount(period);
        return new QuerySpec
        {
            Model = spec.Model,
            Mode = QueryModes.Aggregate,
            Dimensions = [new QueryDimension { Field = timeField, Grain = period.Grain }],
            Measures = breakdown is null ? measures : [measures[0]],
            Breakdown = breakdown,
            Filters = [.. WithoutTime(spec, timeField), Between(timeField, period.HistoryFrom, period.To)],
            Sort = [new QuerySort { Field = timeField, Dir = "asc" }],
            Limit = Math.Min(periods * ((breakdown?.Top ?? 0) + 1), MaxHistoryRows),
        };
    }

    private static int PeriodCount(CommentaryPeriod period) => period.Grain switch
    {
        "month" => (period.To.Year - period.HistoryFrom.Year) * 12 + period.To.Month - period.HistoryFrom.Month + 1,
        "quarter" => ((period.To.Year - period.HistoryFrom.Year) * 12 + period.To.Month - period.HistoryFrom.Month) / 3 + 1,
        "year" => period.To.Year - period.HistoryFrom.Year + 1,
        _ => period.To.DayNumber - period.HistoryFrom.DayNumber + 1,
    };

    private static IEnumerable<QueryFilter> WithoutTime(QuerySpec spec, string timeField)
        => spec.Filters.Where(f => f.Field != timeField);

    private static QueryFilter Between(string field, DateOnly from, DateOnly to) => new()
    {
        Field = field,
        Op = FilterOperators.Between,
        Value = JsonSerializer.SerializeToElement(new[]
        {
            from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        }),
    };
}
