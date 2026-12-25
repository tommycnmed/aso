using AppCore.Application.Interfaces;
using AppCore.Domain.Settings;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Services;

public class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _memoryCache;
    private readonly CacheSettings _cacheSettings;

    public MemoryCacheService(IMemoryCache memoryCache, CacheSettings cacheSettings)
    {
        _memoryCache = memoryCache;
        _cacheSettings = cacheSettings;
    }

    public T? Get<T>(string key)
    {
        return _memoryCache.Get<T>(key);
    }

    public Task<T?> GetAsync<T>(string key)
    {
        return Task.FromResult(_memoryCache.Get<T>(key));
    }

    public void Set<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null)
    {
        var options = new MemoryCacheEntryOptions();
        if (absoluteExpiration.HasValue)
            options.AbsoluteExpirationRelativeToNow = absoluteExpiration;
        else if (_cacheSettings.DefaultExpirationMinutes.HasValue)
            options.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(_cacheSettings.DefaultExpirationMinutes.Value);
            
        if (slidingExpiration.HasValue)
            options.SlidingExpiration = slidingExpiration;

        _memoryCache.Set(key, value, options);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null)
    {
        Set(key, value, absoluteExpiration, slidingExpiration);
        return Task.CompletedTask;
    }

    public void Remove(string key)
    {
        _memoryCache.Remove(key);
    }

    public Task RemoveAsync(string key)
    {
        Remove(key);
        return Task.CompletedTask;
    }

    public bool Exists(string key)
    {
        return _memoryCache.TryGetValue(key, out _);
    }

    public Task<bool> ExistsAsync(string key)
    {
        return Task.FromResult(Exists(key));
    }

    public void RemoveByPrefix(string prefixKey)
    {
        var field = typeof(MemoryCache).GetField("_entries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var entries = field?.GetValue(_memoryCache) as System.Collections.IDictionary;
        
        if (entries == null) return;

        var keysToRemove = new System.Collections.Generic.List<string>();
        foreach (var key in entries.Keys)
        {
            if (key is string s && s.StartsWith(prefixKey))
            {
                keysToRemove.Add(s);
            }
        }

        foreach (var key in keysToRemove)
        {
            _memoryCache.Remove(key);
        }
    }

    public Task RemoveByPrefixAsync(string prefixKey)
    {
        RemoveByPrefix(prefixKey);
        return Task.CompletedTask;
    }

    public Task<bool> TryAcquireLockAsync(string key, string value, TimeSpan expiration)
    {
        if (_memoryCache.TryGetValue(key, out _))
        {
            return Task.FromResult(false);
        }

        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiration
        };
        _memoryCache.Set(key, value, options);
        return Task.FromResult(true);
    }

    public Task ReleaseLockAsync(string key)
    {
        _memoryCache.Remove(key);
        return Task.CompletedTask;
    }
}
