using System;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces;

public interface ICacheService
{
    T? Get<T>(string key);
    Task<T?> GetAsync<T>(string key);
    void Set<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null);
    Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null);
    void Remove(string key);
    Task RemoveAsync(string key);
    void RemoveByPrefix(string prefixKey);
    Task RemoveByPrefixAsync(string prefixKey);
    bool Exists(string key);
    Task<bool> ExistsAsync(string key);
    Task<bool> TryAcquireLockAsync(string key, string value, TimeSpan expiration);
    Task ReleaseLockAsync(string key);
}
