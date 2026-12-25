using AppCore.Domain.Settings;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces.InternalServices;

public interface IIntegrationSettingsProvider
{
    TikTokSettings TikTok { get; }

    LarkSettings Lark { get; }

    Task ReloadAsync(CancellationToken ct = default);
}
