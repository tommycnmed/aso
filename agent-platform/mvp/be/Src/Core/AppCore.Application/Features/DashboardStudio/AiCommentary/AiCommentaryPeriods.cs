using System;
using System.Globalization;
using static AppCore.Domain.Constants.AiCommentaryConstants;

namespace AppCore.Application.Features.DashboardStudio.AiCommentary;

public sealed record CommentaryPeriod(string Frequency, string Key, DateOnly From, DateOnly To, DateOnly HistoryFrom, string Grain)
{
    public string Label => Frequency switch
    {
        Frequencies.Monthly => $"Tháng {From.Month:00}/{From.Year}",
        Frequencies.Quarterly => $"Quý {(From.Month - 1) / 3 + 1}/{From.Year}",
        Frequencies.Yearly => $"Năm {From.Year}",
        _ => $"{DayName(From.DayOfWeek)} {From.Day:00}/{From.Month:00}/{From.Year}",
    };

    private static string DayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Thứ Hai",
        DayOfWeek.Tuesday => "Thứ Ba",
        DayOfWeek.Wednesday => "Thứ Tư",
        DayOfWeek.Thursday => "Thứ Năm",
        DayOfWeek.Friday => "Thứ Sáu",
        DayOfWeek.Saturday => "Thứ Bảy",
        _ => "Chủ nhật",
    };
}

public static class AiCommentaryPeriods
{
    public static bool IsDue(string frequency, DateOnly today) => frequency switch
    {
        Frequencies.Daily => true,
        Frequencies.Monthly => today.Day == 1,
        Frequencies.Quarterly => today.Day == 1 && today.Month % 3 == 1,
        Frequencies.Yearly => today.Day == 1 && today.Month == 1,
        _ => false,
    };

    public static CommentaryPeriod LatestCompleted(string frequency, DateOnly today, int historyPeriods)
    {
        var (from, to) = frequency switch
        {
            Frequencies.Monthly => MonthOf(today.AddMonths(-1)),
            Frequencies.Quarterly => QuarterOf(today.AddMonths(-3)),
            Frequencies.Yearly => (new DateOnly(today.Year - 1, 1, 1), new DateOnly(today.Year - 1, 12, 31)),
            _ => (today.AddDays(-1), today.AddDays(-1)),
        };
        return Build(frequency, from, to, historyPeriods);
    }

    public static CommentaryPeriod FromKey(string frequency, string key, int historyPeriods)
    {
        var (from, to) = frequency switch
        {
            Frequencies.Monthly => MonthOf(DateOnly.ParseExact(key + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture)),
            Frequencies.Quarterly => QuarterOf(new DateOnly(int.Parse(key[..4], CultureInfo.InvariantCulture),
                (int.Parse(key[^1..], CultureInfo.InvariantCulture) - 1) * 3 + 1, 1)),
            Frequencies.Yearly => (new DateOnly(int.Parse(key, CultureInfo.InvariantCulture), 1, 1),
                new DateOnly(int.Parse(key, CultureInfo.InvariantCulture), 12, 31)),
            _ => (DateOnly.ParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture), DateOnly.ParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture)),
        };
        return Build(frequency, from, to, historyPeriods);
    }

    public static DateOnly LastRunDate(string frequency, DateOnly periodTo)
        => frequency == Frequencies.Daily ? periodTo.AddDays(1) : periodTo.AddDays(3);

    private static CommentaryPeriod Build(string frequency, DateOnly from, DateOnly to, int historyPeriods)
    {
        var historyFrom = frequency switch
        {
            Frequencies.Monthly => from.AddMonths(-historyPeriods),
            Frequencies.Quarterly => from.AddMonths(-3 * historyPeriods),
            Frequencies.Yearly => from.AddYears(-historyPeriods),
            _ => from.AddDays(-historyPeriods),
        };
        return new CommentaryPeriod(frequency, KeyOf(frequency, from), from, to, historyFrom, AiCommentaryRules.Grain(frequency));
    }

    private static string KeyOf(string frequency, DateOnly from) => frequency switch
    {
        Frequencies.Monthly => from.ToString("yyyy-MM", CultureInfo.InvariantCulture),
        Frequencies.Quarterly => $"{from.Year}-Q{(from.Month - 1) / 3 + 1}",
        Frequencies.Yearly => from.Year.ToString(CultureInfo.InvariantCulture),
        _ => from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
    };

    private static (DateOnly, DateOnly) MonthOf(DateOnly day)
    {
        var first = new DateOnly(day.Year, day.Month, 1);
        return (first, first.AddMonths(1).AddDays(-1));
    }

    private static (DateOnly, DateOnly) QuarterOf(DateOnly day)
    {
        var first = new DateOnly(day.Year, (day.Month - 1) / 3 * 3 + 1, 1);
        return (first, first.AddMonths(3).AddDays(-1));
    }
}
