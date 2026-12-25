using System.ComponentModel;

namespace AppCore.Domain.Enums
{
    public enum JobTypeEnum
    {
        [Description("Xử lý file Shapefile")]
        ProcessShapeFile = 0,

        [Description("Xử lý file DGN")]
        ProcessDGN = 1,

        [Description("Xử lý file khác")]
        ProcessOther = 2,
    }
}
