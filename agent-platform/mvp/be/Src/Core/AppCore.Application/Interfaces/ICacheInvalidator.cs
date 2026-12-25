namespace AppCore.Application.Interfaces;

public interface ICacheInvalidator
{
    string[] CacheKeys { get; }

    string[] CachePrefixes { get; }
}
