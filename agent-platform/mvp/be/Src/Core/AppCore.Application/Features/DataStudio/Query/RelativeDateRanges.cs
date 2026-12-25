using System;
using System.Collections.Generic;

namespace AppCore.Application.Features.DataStudio.Query;

public sealed record DateRange(DateOnly From, DateOnly To)
{
    public int Days => To.DayNumber - From.DayNumber;

    public DateRange Previous()
    {
        if (From.Day == 1 && To.Day == 1)
        {
            var months = (To.Year - From.Year) * 12 + To.Month - From.Month;
            return new DateRange(From.AddMonths(-months), From);
        }
        return new DateRange(From.AddDays(-Days), From);
    }
}

public static class RelativeDateRanges
{
    public static readonly IReadOnlyList<string> Codes =
    [
        "today", "yesterday",
        "last_7_days", "last_14_days", "last_30_days", "last_90_days", "last_365_days",
        "this_week", "last_week", "wtd",
        "this_month", "last_month", "mtd", "last_3_months", "last_6_months",
        "this_quarter", "last_quarter", "qtd",
        "this_year", "last_year", "ytd",
    ];

    public static DateRange? Resolve(string code, DateOnly today)
    {
        var tomorrow = today.AddDays(1);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var quarterStart = new DateOnly(today.Year, (today.Month - 1) / 3 * 3 + 1, 1);
        var yearStart = new DateOnly(today.Year, 1, 1);

        return code switch
        {
            "today" => new DateRange(today, tomorrow),
            "yesterday" => new DateRange(today.AddDays(-1), today),
            "last_7_days" => new DateRange(today.AddDays(-6), tomorrow),
            "last_14_days" => new DateRange(today.AddDays(-13), tomorrow),
            "last_30_days" => new DateRange(today.AddDays(-29), tomorrow),
            "last_90_days" => new DateRange(today.AddDays(-89), tomorrow),
            "last_365_days" => new DateRange(today.AddDays(-364), tomorrow),
            "this_week" => new DateRange(monday, monday.AddDays(7)),
            "last_week" => new DateRange(monday.AddDays(-7), monday),
            "wtd" => new DateRange(monday, tomorrow),
            "this_month" => new DateRange(monthStart, monthStart.AddMonths(1)),
            "last_month" => new DateRange(monthStart.AddMonths(-1), monthStart),
            "mtd" => new DateRange(monthStart, tomorrow),
            "last_3_months" => new DateRange(monthStart.AddMonths(-2), tomorrow),
            "last_6_months" => new DateRange(monthStart.AddMonths(-5), tomorrow),
            "this_quarter" => new DateRange(quarterStart, quarterStart.AddMonths(3)),
            "last_quarter" => new DateRange(quarterStart.AddMonths(-3), quarterStart),
            "qtd" => new DateRange(quarterStart, tomorrow),
            "this_year" => new DateRange(yearStart, yearStart.AddYears(1)),
            "last_year" => new DateRange(yearStart.AddYears(-1), yearStart),
            "ytd" => new DateRange(yearStart, tomorrow),
            _ => null,
        };
    }

    public static DateTimeOffset StartOfDayUtc(DateOnly date, string timeZone)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var zone = FindZone(timeZone);
        var offset = zone?.GetUtcOffset(local) ?? (timeZone == "Asia/Ho_Chi_Minh" ? TimeSpan.FromHours(7) : TimeSpan.Zero);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    public static DateOnly TodayIn(string timeZone, DateTimeOffset? now = null)
    {
        var utcNow = now ?? DateTimeOffset.UtcNow;
        var zone = FindZone(timeZone);
        var local = zone is null ? utcNow.ToOffset(TimeSpan.FromHours(7)) : TimeZoneInfo.ConvertTime(utcNow, zone);
        return DateOnly.FromDateTime(local.DateTime);
    }

    private static TimeZoneInfo? FindZone(string timeZone)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZone);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return null;
        }
    }
}
