using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.DashboardStudio
{
    public class AppRole : TenantBaseEntity<Guid>
    {
        public Guid AppId { get; set; }

        public string Code { get; set; } = null!;

        public string Name { get; set; } = null!;

        public bool IsSystem { get; set; }

        public int SortOrder { get; set; }
    }

    public class AppRoleMember : TenantBaseEntity<Guid>
    {
        public Guid RoleId { get; set; }

        public string SubjectType { get; set; } = null!;

        public string SubjectValue { get; set; } = null!;
    }

    public class AppRolePagePerm : TenantBaseEntity<Guid>
    {
        public Guid RoleId { get; set; }

        public Guid? MenuNodeId { get; set; }

        public bool CanView { get; set; } = true;

        public bool CanExport { get; set; } = true;

        public string ActionsMode { get; set; } = "all";

        public string? ActionRulesJson { get; set; }
    }

    public class AppRoleDataPerm : TenantBaseEntity<Guid>
    {
        public Guid RoleId { get; set; }

        public Guid? ModelId { get; set; }

        public Guid? DatasetId { get; set; }

        public bool CanView { get; set; } = true;

        public bool CanAdd { get; set; }

        public bool CanEdit { get; set; }

        public bool CanDelete { get; set; }

        public string? RowConditionJson { get; set; }

        public string[] HiddenFields { get; set; } = Array.Empty<string>();
    }
}
