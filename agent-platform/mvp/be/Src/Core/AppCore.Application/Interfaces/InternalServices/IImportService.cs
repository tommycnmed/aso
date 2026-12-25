using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.DTOs;

namespace AppCore.Application.Interfaces.InternalServices;

public interface IImportService
{
    Task<List<Dictionary<string, string>>> ImportAsync(Stream stream, string fileName, ImportSetting? settings = null, CancellationToken cancellationToken = default);

    List<T> ConvertTo<T>(List<Dictionary<string, string>> importData, int headerCount = 1) where T : new();
}
