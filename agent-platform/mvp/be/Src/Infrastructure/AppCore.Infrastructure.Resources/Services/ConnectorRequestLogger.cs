using AppCore.Application.Interfaces;
using AppCore.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services;

public interface IConnectorRequestLogger
{
    Task LogAsync(Guid connectionId, string method, string path, int? statusCode, string? resultCode, string? errorMessage, bool success, int durationMs);
}

public sealed class ConnectorRequestLogger(IServiceScopeFactory scopeFactory, ILogger<ConnectorRequestLogger> logger)
    : IConnectorRequestLogger
{
    public async Task LogAsync(Guid connectionId, string method, string path, int? statusCode, string? resultCode, string? errorMessage, bool success, int durationMs)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IApplicationUnitOfWork>();
            await uow.Repository<ConnectorRequestLog>().AddAsync(new ConnectorRequestLog
            {
                Id = Guid.NewGuid(),
                ConnectionId = connectionId,
                Method = method,
                Path = Truncate(path, 900)!,
                StatusCode = statusCode,
                ResultCode = Truncate(resultCode, 64),
                ErrorMessage = Truncate(errorMessage, 500),
                Success = success,
                DurationMs = durationMs,
                RequestedAt = DateTimeOffset.UtcNow,
            });
            await uow.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không ghi được nhật ký request connector (connection {ConnectionId}, {Method} {Path}).", connectionId, method, path);
        }
    }

    private static string? Truncate(string? value, int max)
        => value is null || value.Length <= max ? value : value[..max] + "…";
}
