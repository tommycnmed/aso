namespace AppCore.Application.Interfaces.InternalServices;

public static class EntitySyncQueueNames
{
    public const string Queue = "entity-changed-queue";
    public const string DeadLetterQueue = "entity-changed-dlq";
    public const string ConsumerGroup = "appcore-entity-sync";
}