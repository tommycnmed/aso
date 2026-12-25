using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;

namespace AppCore.Domain.Enums
{
    public enum DepartmentEnum
    {
        [Description("Ban Giám đốc")]
        BOD = 0,

        [Description("Hành chính nhân sự")]
        HR_ADMIN = 1,

        [Description("Kinh doanh - Chăm sóc khách hàng")]
        SALES_CS = 2,

        [Description("Marketing")]
        MARKETING = 3,

        [Description("Vận hành sàn TMĐT")]
        ECOM_OPERATIONS = 4,

        [Description("Quản lý kho")]
        WAREHOUSE = 5,

        [Description("Tài chính kế toán")]
        FINANCE_ACCOUNTING = 6,
    }

    public static class DepartmentEnums
    {
        public static readonly IReadOnlyList<string> Codes =
            Enum.GetValues<DepartmentEnum>().Select(d => d.ToString()).ToList();

        public static bool IsValid(string? code)
            => !string.IsNullOrWhiteSpace(code)
               && Enum.TryParse<DepartmentEnum>(code, ignoreCase: true, out _);

        public static bool IsValidOrEmpty(string? code)
            => string.IsNullOrWhiteSpace(code) || IsValid(code);

        public static string? Normalize(string? code)
            => !string.IsNullOrWhiteSpace(code)
               && Enum.TryParse<DepartmentEnum>(code, ignoreCase: true, out var parsed)
                ? parsed.ToString()
                : null;

        public static string? GetLabel(string? code)
        {
            if (Normalize(code) is not { } normalized)
                return null;

            var field = typeof(DepartmentEnum).GetField(normalized);
            return field?.GetCustomAttribute<DescriptionAttribute>()?.Description;
        }
    }
}
