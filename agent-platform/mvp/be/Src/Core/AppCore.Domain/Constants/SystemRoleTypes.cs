using System.Collections.Generic;

namespace AppCore.Domain.Enums
{
    public static class SystemRoleTypes
    {
        public static class Tenant
        {
            public const string Admin = "TenantAdmin";
            public const string User = "TenantUser";
        }

        public static class Integration
        {
            public const string RawDataIngest = "RawDataIngest";
        }

        public static readonly IReadOnlyDictionary<string, string> RoleDescriptions = new Dictionary<string, string>
        {
            { Tenant.Admin, "Quản trị viên của một tenant cụ thể" },
            { Tenant.User, "Người dùng thông thường với quyền truy cập cơ bản" },
            { Integration.RawDataIngest, "Tài khoản dịch vụ nhận dữ liệu thô từ nguồn bên ngoài" }
        };
    }
}
