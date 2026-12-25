using System;
using System.Collections.Generic;

namespace AppCore.Domain.Constants
{
    public static class TenantPlanTypes
    {
        public const string Free = "Free";
        public const string Trial = "Trial";
        public const string Pilot = "Pilot";
        public const string Professional = "Professional";
        public const string Enterprise = "Enterprise";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Free, Trial, Pilot, Professional, Enterprise,
        };

        public static string? Normalize(string? plan)
        {
            if (string.IsNullOrWhiteSpace(plan))
                return null;

            var value = plan.Trim();
            return value.ToLowerInvariant() switch
            {
                "free" => Free,
                "trial" => Trial,
                "pilot" => Pilot,
                "professional" or "pro" => Professional,
                "enterprise" or "enter" => Enterprise,
                _ => null,
            };
        }

        public static bool IsValid(string? plan) => Normalize(plan) is not null;

        public static string GetLabel(string? plan) => Normalize(plan) switch
        {
            Free => "Miễn phí",
            Trial => "Dùng thử",
            Pilot => "Pilot",
            Professional => "Professional",
            Enterprise => "Enterprise",
            _ => string.IsNullOrWhiteSpace(plan) ? "Không xác định" : plan.Trim(),
        };

        public static DateTimeOffset? GetExpiresAt(string? plan, DateTimeOffset from) => Normalize(plan) switch
        {
            Trial => from.AddDays(3),
            Pilot => from.AddDays(30),
            Professional => from.AddMonths(3),
            Enterprise => from.AddYears(1),
            _ => null,
        };

        public static DateTimeOffset? GetRenewedExpiresAt(
            string? currentPlan,
            DateTimeOffset? currentExpiresAt,
            string? plan,
            int periods,
            DateTimeOffset now)
        {
            if (periods < 1)
                throw new ArgumentOutOfRangeException(nameof(periods), "Số kỳ gia hạn phải >= 1.");

            var samePlan = Normalize(currentPlan) is { } current && current == Normalize(plan);
            var from = samePlan && currentExpiresAt is { } expiresAt && expiresAt > now ? expiresAt : now;

            DateTimeOffset? result = from;
            for (var i = 0; i < periods && result is not null; i++)
                result = GetExpiresAt(plan, result.Value);
            return result;
        }
    }
}
