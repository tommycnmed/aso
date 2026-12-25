using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Constants;
using AppCore.Domain.Settings;
using AppCore.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Persistence.Services;

public sealed class IntegrationSettingsProvider : IIntegrationSettingsProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<TikTokSettings> _tiktokDefaults;
    private readonly IOptions<LarkSettings> _larkDefaults;
    private readonly object _sync = new();
    private (TikTokSettings TikTok, LarkSettings Lark)? _snapshot;

    public IntegrationSettingsProvider(
        IServiceScopeFactory scopeFactory,
        IOptions<TikTokSettings> tiktokDefaults,
        IOptions<LarkSettings> larkDefaults)
    {
        _scopeFactory = scopeFactory;
        _tiktokDefaults = tiktokDefaults;
        _larkDefaults = larkDefaults;
    }

    public TikTokSettings TikTok => GetSnapshot().TikTok;

    public LarkSettings Lark => GetSnapshot().Lark;

    public async Task ReloadAsync(CancellationToken ct = default)
    {
        var snapshot = await LoadAsync(ct);
        lock (_sync)
        {
            _snapshot = snapshot;
        }
    }

    private (TikTokSettings TikTok, LarkSettings Lark) GetSnapshot()
    {
        var current = _snapshot;
        if (current is not null)
            return current.Value;

        ReloadAsync().GetAwaiter().GetResult();
        return _snapshot ?? (_tiktokDefaults.Value, _larkDefaults.Value);
    }

    private async Task<(TikTokSettings TikTok, LarkSettings Lark)> LoadAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MasterDbContext>();

        var rows = await db.IntegrationSettings.AsNoTracking()
            .Where(x => !x.IsDeleted
                        && (x.Key == IntegrationSettingKeys.TikTok || x.Key == IntegrationSettingKeys.Lark))
            .ToListAsync(ct);

        var tiktok = Deserialize<TikTokSettings>(rows.FirstOrDefault(x => x.Key == IntegrationSettingKeys.TikTok)?.ValueJson)
                     ?? _tiktokDefaults.Value;
        var lark = Deserialize<LarkSettings>(rows.FirstOrDefault(x => x.Key == IntegrationSettingKeys.Lark)?.ValueJson)
                   ?? _larkDefaults.Value;
        return (tiktok, lark);

        static T? Deserialize<T>(string? json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            try
            {
                return JsonSerializer.Deserialize<T>(json, JsonOptions);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
