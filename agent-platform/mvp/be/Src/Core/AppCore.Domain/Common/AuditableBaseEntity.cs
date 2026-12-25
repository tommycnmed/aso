using System;

namespace AppCore.Domain.Common
{
    public abstract class AuditableBaseEntity<TKey> : BaseEntity<TKey>
    {
        public Guid? CreatedBy { get; set; }
        public DateTimeOffset Created { get; set; }
        public Guid? LastModifiedBy { get; set; }
        public DateTimeOffset? LastModified { get; set; }

        public bool IsDeleted { get; set; }
        public DateTimeOffset? DeletedAt { get; set; }
        public string? DeletedBy { get; set; }
    }

    public abstract class AuditableBaseEntity : AuditableBaseEntity<Guid>
    {
    }
}
