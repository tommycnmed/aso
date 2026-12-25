namespace AppCore.Domain.Constants
{
    public static class ReportConstants
    {
        public static class Statuses
        {
            public const string Draft = "draft";

            public const string Pending = "pending";

            public const string Approved = "approved";

            public const string Rejected = "rejected";
        }

        public static class ShareStatuses
        {
            public const string Pending = "pending";
            public const string Approved = "approved";
            public const string Rejected = "rejected";
        }

        public static class Sources
        {
            public const string Manual = "manual";

            public const string Ai = "ai";
        }

        public static class Tabs
        {
            public const string All = "all";

            public const string Inbox = "inbox";
        }

        public static class Periods
        {
            public const string Last7Days = "7d";
            public const string Last30Days = "30d";
            public const string Last90Days = "90d";

            public static string Normalize(string? period)
                => period switch
                {
                    Last7Days => Last7Days,
                    Last90Days => Last90Days,
                    _ => Last30Days,
                };
        }

        public const string DefaultAiDepartmentCode = "BOD";
    }
}
