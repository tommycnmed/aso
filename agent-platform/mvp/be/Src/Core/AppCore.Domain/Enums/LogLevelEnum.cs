using System.ComponentModel;

namespace AppCore.Domain.Enums
{
    public enum LogLevelEnum
    {
        [Description("Thông tin")]
        Info = 0,

        [Description("Cảnh báo")]
        Warning = 1,

        [Description("Lỗi")]
        Error = 2
    }
}
