using AppCore.Application.DTOs;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces.InternalServices;

public interface IExportService
{
    Task<byte[]> ExportToXlsxAsync<T>(IEnumerable<T> data, string sheetName, List<ExportColumnSetting<T>> columnSettings);

    Task<byte[]> ExportToCsvAsync<T>(IEnumerable<T> data, List<ExportColumnSetting<T>> columnSettings, string separator = ",");
}
