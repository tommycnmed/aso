using AppCore.Application.Interfaces;
using AppCore.Domain.Settings;
using Microsoft.Extensions.Caching.Distributed;
using Newtonsoft.Json;
using System;
using System.Text;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Services;

public class RedisCacheService : ICacheService
{
    private readonly IDistributedCache _distributedCache;
    private readonly CacheSettings _cacheSettings;
    private readonly StackExchange.Redis.IConnectionMultiplexer _redis;
    private const string KeyPrefix = "AppCore:";

    public RedisCacheService(IDistributedCache distributedCache, CacheSettings cacheSettings, StackExchange.Redis.IConnectionMultiplexer redis)
    {
        _distributedCache = distributedCache;
        _cacheSettings = cacheSettings;
        _redis = redis;
    }

    public T? Get<T>(string key)
    {
        var data = _distributedCache.Get(GetPrefixedKey(key));
        if (data == null)
            return default;

        var json = Encoding.UTF8.GetString(data);
        return JsonConvert.DeserializeObject<T>(json);
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        var data = await _distributedCache.GetAsync(GetPrefixedKey(key));
        if (data == null)
            return default;

        var json = Encoding.UTF8.GetString(data);
        return JsonConvert.DeserializeObject<T>(json);
    }

    public void Set<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null)
    {
        var json = JsonConvert.SerializeObject(value);
        var data = Encoding.UTF8.GetBytes(json);

        var options = new DistributedCacheEntryOptions();
        if (absoluteExpiration.HasValue)
            options.AbsoluteExpirationRelativeToNow = absoluteExpiration;
        else if (_cacheSettings.DefaultExpirationMinutes.HasValue)
            options.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(_cacheSettings.DefaultExpirationMinutes.Value);

        if (slidingExpiration.HasValue)
            options.SlidingExpiration = slidingExpiration;

        _distributedCache.Set(GetPrefixedKey(key), data, options);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpiration = null, TimeSpan? slidingExpiration = null)
    {
        var json = JsonConvert.SerializeObject(value);
        var data = Encoding.UTF8.GetBytes(json);

        var options = new DistributedCacheEntryOptions();
        if (absoluteExpiration.HasValue)
            options.AbsoluteExpirationRelativeToNow = absoluteExpiration;
        else if (_cacheSettings.DefaultExpirationMinutes.HasValue)
            options.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(_cacheSettings.DefaultExpirationMinutes.Value);
        if (slidingExpiration.HasValue)
            options.SlidingExpiration = slidingExpiration;

        await _distributedCache.SetAsync(GetPrefixedKey(key), data, options);
    }

    public void Remove(string key)
    {
        _distributedCache.Remove(GetPrefixedKey(key));
    }

    public async Task RemoveAsync(string key)
    {
        await _distributedCache.RemoveAsync(GetPrefixedKey(key));
    }

    public bool Exists(string key)
    {
        return _distributedCache.Get(GetPrefixedKey(key)) != null;
    }

    public async Task<bool> ExistsAsync(string key)
    {
        return await _distributedCache.GetAsync(GetPrefixedKey(key)) != null;
    }

    public void RemoveByPrefix(string prefixKey)
    {
        var endpoints = _redis.GetEndPoints();
        foreach (var endpoint in endpoints)
        {
            var server = _redis.GetServer(endpoint);
            var keys = server.Keys(pattern: GetPrefixedKey(prefixKey) + "*");
            foreach (var key in keys)
            {
                _distributedCache.Remove(key!);
            }
        }
    }

    public async Task RemoveByPrefixAsync(string prefixKey)
    {
        var endpoints = _redis.GetEndPoints();
        foreach (var endpoint in endpoints)
        {
            var server = _redis.GetServer(endpoint);
            foreach (var key in server.Keys(pattern: GetPrefixedKey(prefixKey) + "*"))
            {
                await _distributedCache.RemoveAsync(key!);
            }
        }
    }

    public async Task<bool> TryAcquireLockAsync(string key, string value, TimeSpan expiration)
    {
        var db = _redis.GetDatabase();
        return await db.StringSetAsync(GetPrefixedKey(key), value, expiration, StackExchange.Redis.When.NotExists);
    }

    public async Task ReleaseLockAsync(string key)
    {
        var db = _redis.GetDatabase();
        await db.KeyDeleteAsync(GetPrefixedKey(key));
    }

    private string GetPrefixedKey(string key) => $"{KeyPrefix}{key}";
}
