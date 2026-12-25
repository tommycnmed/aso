namespace TraCuuGCN.Application.Helpers
{
    public static class AppConsts
    {
        public static class DpPermissions
        {
            public const string VIEW = "DP_VIEW";
            public const string ADD = "DP_ADD";
            public const string UPDATE = "DP_UPDATE";
        }

        public static class RabbitMQQueues
        {
            public const string JOB_PROCESSING_SHAPEFILE_QUEUE = "job-processing-shapefile-queue";
            public const string JOB_PROCESSING_CLEAR_CACHE_QUEUE = "clear-cache-queue";
            public const string JOB_PROCESSING_CAL_THUA_DAT_GPMB_QUEUE = "job-processing-thua-dat-gpmb-queue";
        }
    }
}