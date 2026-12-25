using System.ComponentModel;

namespace AppCore.Domain.Enums
{
    public enum JobStatusEnum
    {
        [Description("Đang chờ xử lý")]
        Pending = 0,

        [Description("Đang xử lý")]
        Processing = 1,

        [Description("Hoàn thành")]
        Completed = 2,

        [Description("Thất bại")]
        Failed = 3
    }
}
