using System;
using System.Collections.Generic;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities
{
    public class User : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }
        public string Email { get; set; } = null!;
        public string FullName { get; set; } = null!;
        public string? AvatarUrl { get; set; }
        public string Role { get; set; } = "Member";
        public string? DepartmentCode { get; set; }
        public string? ExternalUserId { get; set; }
        public string AuthProvider { get; set; } = "platform";
        public bool IsActive { get; set; } = true;
        public DateTimeOffset? LastLoginAt { get; set; }
    }
}
