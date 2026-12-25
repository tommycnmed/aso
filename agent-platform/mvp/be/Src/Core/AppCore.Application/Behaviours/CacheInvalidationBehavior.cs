using System;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using Microsoft.Extensions.Logging;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Behaviours;

public class CacheInvalidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICacheInvalidator
{
    private readonly ICacheService _cacheService;
    private readonly ILogger<CacheInvalidationBehavior<TRequest, TResponse>> _logger;

    public CacheInvalidationBehavior(ICacheService cacheService, ILogger<CacheInvalidationBehavior<TRequest, TResponse>> logger)
    {
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken = default)
    {
        var response = await next();

        if (response is BaseResult result && result.Success)
        {
            if (request.CacheKeys != null)
            {
                foreach (var key in request.CacheKeys)
                {
                    _logger.LogInformation("Invalidating cache for key: {CacheKey} after successful {CommandName}", key, typeof(TRequest).Name);
                    await _cacheService.RemoveAsync(key);
                }
            }

            if (request.CachePrefixes != null)
            {
                foreach (var prefix in request.CachePrefixes)
                {
                    _logger.LogInformation("Invalidating cache for prefix: {CachePrefix} after successful {CommandName}", prefix, typeof(TRequest).Name);
                    await _cacheService.RemoveByPrefixAsync(prefix);
                }
            }
        }

        return response;
    }
}
