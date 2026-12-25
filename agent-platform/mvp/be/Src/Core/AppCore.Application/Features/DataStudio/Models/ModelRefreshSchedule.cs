using System;
using System.Linq;
using System.Text.Json;

namespace AppCore.Application.Features.DataStudio.Models;

public sealed record ModelRefreshPolicy
{
    public bool OnSync { get; init; } = true;

    public bool OnForm { get; init; } = true;

    public int? IntervalMinutes { get; init; }

    public string? Cron { get; init; }
}

public static class ModelRefreshSchedule
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static ModelRefreshPolicy Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new ModelRefreshPolicy();
        try
        {
            return JsonSerializer.Deserialize<ModelRefreshPolicy>(json, JsonOptions) ?? new ModelRefreshPolicy();
        }
        catch (JsonException)
        {
            return new ModelRefreshPolicy();
        }
    }

    public static string? Validate(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        ModelRefreshPolicy policy;
        try
        {
            policy = JsonSerializer.Deserialize<ModelRefreshPolicy>(json, JsonOptions) ?? new ModelRefreshPolicy();
        }
        catch (JsonException ex)
        {
            return $"refreshPolicyJson không phải JSON hợp lệ: {ex.Message}";
        }

        if (policy.IntervalMinutes is <= 0)
            return "intervalMinutes phải lớn hơn 0.";
        if (!string.IsNullOrWhiteSpace(policy.Cron) && !IsValidCron(policy.Cron))
            return "cron không hợp lệ — dùng 5 trường, ví dụ \"0 * * * *\".";
        return null;
    }

    public static bool HasSchedule(ModelRefreshPolicy policy)
        => policy.IntervalMinutes is > 0 || !string.IsNullOrWhiteSpace(policy.Cron);

    public static bool IsDue(ModelRefreshPolicy policy, DateTimeOffset? lastRefreshedAt, DateTimeOffset now)
    {
        if (policy.IntervalMinutes is > 0)
            return lastRefreshedAt is null || lastRefreshedAt.Value + TimeSpan.FromMinutes(policy.IntervalMinutes.Value) <= now;

        if (!string.IsNullOrWhiteSpace(policy.Cron))
        {
            if (!CronMatches(policy.Cron, now))
                return false;
            var minuteStart = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, now.Offset);
            return lastRefreshedAt is null || lastRefreshedAt.Value < minuteStart;
        }

        return false;
    }

    public static bool CronMatches(string expression, DateTimeOffset now)
    {
        var fields = expression.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (fields.Length != 5)
            return false;

        var local = now.ToOffset(VietnamOffset);
        var dow = ((int)local.DayOfWeek + 6) % 7;
        return MatchField(fields[0], local.Minute, 0, 59)
            && MatchField(fields[1], local.Hour, 0, 23)
            && MatchField(fields[2], local.Day, 1, 31)
            && MatchField(fields[3], local.Month, 1, 12)
            && MatchField(fields[4], dow, 0, 6);
    }

    public static bool IsValidCron(string expression)
        => expression.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length == 5;

    private static bool MatchField(string field, int value, int min, int max)
    {
        if (string.IsNullOrWhiteSpace(field))
            return false;

        foreach (var part in field.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var token = part;
            var step = 1;
            var slash = token.IndexOf('/');
            if (slash >= 0)
            {
                if (!int.TryParse(token[(slash + 1)..], out step) || step <= 0)
                    return false;
                token = token[..slash];
            }

            int start;
            int end;
            if (token == "*")
            {
                start = min;
                end = max;
            }
            else if (token.Contains('-'))
            {
                var pair = token.Split('-');
                if (pair.Length != 2 || !int.TryParse(pair[0], out start) || !int.TryParse(pair[1], out end))
                    return false;
            }
            else
            {
                if (!int.TryParse(token, out start))
                    return false;
                end = slash >= 0 ? max : start;
            }

            if (start < min || end > max || start > end)
                return false;
            if (value >= start && value <= end && (value - start) % step == 0)
                return true;
        }

        return false;
    }
}
