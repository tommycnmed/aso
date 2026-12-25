using System;
using AppCore.Application.Interfaces;
using Microsoft.Extensions.Logging;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Behaviours;

public class CachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICacheableQuery
{
    private readonly ICacheService _cacheService;
    private readonly ILogger<CachingBehavior<TRequest, TResponse>> _logger;

    public CachingBehavior(ICacheService cacheService, ILogger<CachingBehavior<TRequest, TResponse>> logger)
    {
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken = default)
    {
        var cacheKey = request.CacheKey;
        
        var cachedResponse = await _cacheService.GetAsync<TResponse>(cacheKey);
        if (cachedResponse != null)
        {
            _logger.LogInformation("Cache hit for {QueryName} with key: {CacheKey}", typeof(TRequest).Name, cacheKey);
            return cachedResponse;
        }

        _logger.LogInformation("Cache miss for {QueryName} with key: {CacheKey}. Executing query...", typeof(TRequest).Name, cacheKey);
        var response = await next();

        if (response != null)
        {
            await _cacheService.SetAsync(cacheKey, response, request.Expiration);
        }

        return response;
    }
}
