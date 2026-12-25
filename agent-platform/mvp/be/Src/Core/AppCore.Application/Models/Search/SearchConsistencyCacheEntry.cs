namespace AppCore.Application.Models.Search;

public sealed record SearchConsistencyCacheEntry<TDocument>(TDocument Document, object LastModified) where TDocument : class;
