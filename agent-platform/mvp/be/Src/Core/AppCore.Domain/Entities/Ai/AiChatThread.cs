using System;
using AppCore.Domain.Common;

namespace AppCore.Domain.Entities.Ai
{
    public class AiChatThread : TenantBaseEntity<Guid>
    {
        public Guid UserId { get; set; }

        public string? Title { get; set; }

        public string ContextType { get; set; } = Constants.AiChatConstants.ContextTypes.Widget;

        public string ContextKey { get; set; } = null!;

        public Guid? SubTenantId { get; set; }

        public string? DepartmentCode { get; set; }

        public DateTimeOffset? LastMessageAtUtc { get; set; }
    }
}
