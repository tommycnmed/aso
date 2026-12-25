using System;
using NPOI.SS.UserModel;

namespace AppCore.Application.DTOs
{
    public class ExportColumnSetting<T>
    {
        public string HeaderName { get; set; } = string.Empty;

        public Func<T, object?> ValueSelector { get; set; } = _ => null;

        public string? DataFormat { get; set; }

        public double Width { get; set; } = 20;

        public bool WrapText { get; set; }

        public HorizontalAlignment? Alignment { get; set; }
    }
}
