using System.Collections.Generic;

namespace AppCore.Domain.Constants
{
    public static class AiCommentaryConstants
    {
        public static class Frequencies
        {
            public const string Daily = "daily";
            public const string Monthly = "monthly";
            public const string Quarterly = "quarterly";
            public const string Yearly = "yearly";

            public static readonly IReadOnlySet<string> All = new HashSet<string> { Daily, Monthly, Quarterly, Yearly };
        }

        public static class TaskStatuses
        {
            public const string Pending = "pending";
            public const string Running = "running";
            public const string Succeeded = "succeeded";
            public const string Failed = "failed";
            public const string SkippedNoAi = "skipped_no_ai";
            public const string SkippedNoData = "skipped_no_data";
            public const string Expired = "expired";
            public const string Cancelled = "cancelled";
        }

        public static class Triggers
        {
            public const string Cron = "cron";
            public const string Manual = "manual";
        }

        public const string WidgetKeyPrefix = "w:";
    }
}
