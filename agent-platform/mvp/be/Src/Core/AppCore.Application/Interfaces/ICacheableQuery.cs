using System;

namespace AppCore.Application.Interfaces;

public interface ICacheableQuery
{
    string CacheKey { get; }

    TimeSpan? Expiration { get; }
}
