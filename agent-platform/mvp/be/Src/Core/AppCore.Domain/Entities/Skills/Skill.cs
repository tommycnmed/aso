using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Skills
{
    public class Skill : TenantBaseEntity<Guid>
    {
        public string Code { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string? Description { get; set; }

        public string Status { get; set; } = "draft";
    }

    public class SkillVersion : TenantBaseEntity<Guid>
    {
        public Guid SkillId { get; set; }

        public int Version { get; set; }

        public string Status { get; set; } = "draft";

        public string SkillMd { get; set; } = null!;

        public string FilesJson { get; set; } = "{}";

        public string ParametersJson { get; set; } = "[]";

        public string Checksum { get; set; } = null!;

        public string? Changelog { get; set; }

        public DateTimeOffset? PublishedAt { get; set; }
    }

    public class SkillAssignment : TenantBaseEntity<Guid>
    {
        public Guid SkillId { get; set; }

        public string TargetType { get; set; } = null!;

        public string TargetValue { get; set; } = "";

        public bool Enabled { get; set; } = true;

        public int? PinnedVersion { get; set; }
    }

    public class SkillCustomization : TenantBaseEntity<Guid>
    {
        public Guid SkillId { get; set; }

        public string ScopeType { get; set; } = null!;

        public string ScopeValue { get; set; } = "";

        public string ParameterValuesJson { get; set; } = "{}";

        public string? ExtraInstructions { get; set; }

        public string Status { get; set; } = "pending";

        public string? ReviewedBy { get; set; }

        public DateTimeOffset? ReviewedAt { get; set; }

        public string? ReviewNote { get; set; }
    }

    public class SkillUsageLog : TenantBaseEntity<Guid>
    {
        public Guid SkillId { get; set; }

        public int VersionNumber { get; set; }

        public Guid? UserId { get; set; }

        public string Channel { get; set; } = null!;

        public DateTimeOffset UsedAt { get; set; }
    }
}
