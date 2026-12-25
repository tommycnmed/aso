using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Forms
{
    public class DynamicForm : TenantBaseEntity<Guid>
    {
        public Guid? SubTenantId { get; set; }

        public string Code { get; set; } = null!;

        public string Name { get; set; } = null!;

        public string? Description { get; set; }

        public string Status { get; set; } = "draft";

        public Guid? DatasetId { get; set; }

        public string DraftSchemaJson { get; set; } = "{}";

        public int? PublishedVersion { get; set; }

        public string? SettingsJson { get; set; }
    }

    public class DynamicFormVersion : TenantBaseEntity<Guid>
    {
        public Guid FormId { get; set; }

        public int Version { get; set; }

        public string SchemaJson { get; set; } = "{}";

        public string JsonSchemaJson { get; set; } = "{}";

        public DateTimeOffset PublishedAt { get; set; }

        public Guid? PublishedBy { get; set; }
    }
}
