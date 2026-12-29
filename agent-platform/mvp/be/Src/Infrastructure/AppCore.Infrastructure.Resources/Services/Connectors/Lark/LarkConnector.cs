using AppCore.Application.Features.Connections;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Domain.Entities;
using AppCore.Domain.Settings;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services.Connectors.Lark;

public sealed class LarkConnector : IDataConnector
{
    private const string BitableRefPrefix = "bt";
    private const string SheetRefPrefix = "sh";
    private const string SheetLastColumn = "ZZ";
    private const int MaxSheetRowsPerFetch = 500;

    private readonly LarkApiClient _client;
    private readonly IIntegrationSettingsProvider _settingsProvider;
    private readonly ILogger<LarkConnector> _logger;

    public LarkConnector(LarkApiClient client, IIntegrationSettingsProvider settingsProvider, ILogger<LarkConnector> logger)
    {
        _client = client;
        _settingsProvider = settingsProvider;
        _logger = logger;
    }

    private LarkSettings Settings => _settingsProvider.Lark;

    public string ConnectorType => "lark";

    public bool IsSimulated => false;

    public bool IsConfigured => _client.IsConfigured;

    public async Task<ConnectorHealthResult> TestAsync(Connection connection, CancellationToken ct = default)
    {
        try
        {
            var source = ResolveSourceRef(connection);
            if (source is null)
                return new ConnectorHealthResult(
                    false,
                    "Lark: chưa có token nguồn dữ liệu — bấm 'Sửa thông tin' để nhập ID/URL folder, Base hoặc wiki Lark (hoặc cấu hình FolderToken toàn cục trong cấu hình hệ thống (mục Integrations)).",
                    "unhealthy");

            var resolved = await ResolveSourceAsync(connection, source, ct);
            var message = resolved.Kind switch
            {
                LarkSourceKind.Folder => $"Kết nối Lark OK — folder có {resolved.Files!.Count} file (Base: {resolved.Files.Count(f => f.Type == "bitable")}, Sheet: {resolved.Files.Count(f => f.Type == "sheet")}).",
                LarkSourceKind.Base => $"Kết nối Lark OK — Base '{await BaseNameAsync(connection, resolved, ct)}' có {resolved.Tables!.Count} bảng.",
                _ => $"Kết nối Lark OK — Sheet '{resolved.Title ?? resolved.Token}' có {(await _client.ListSheetTabsAsync(connection, resolved.Token, ct)).Count} trang tính.",
            };
            return new ConnectorHealthResult(true, message, "healthy", connection.ExternalAccountName);
        }
        catch (LarkApiException ex)
        {
            _logger.LogWarning(ex, "Kiểm tra kết nối Lark thất bại (connection {ConnectionId}).", connection.Id);
            return new ConnectorHealthResult(false, ex.Message, "unhealthy");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Kiểm tra kết nối Lark thất bại (connection {ConnectionId}).", connection.Id);
            return new ConnectorHealthResult(false, $"Lark: {ex.Message}", "unhealthy");
        }
    }

    public async Task<IReadOnlyList<DiscoveredDataset>> DiscoverAsync(Connection connection, CancellationToken ct = default)
    {
        var source = ResolveSourceRef(connection)
            ?? throw new InvalidOperationException("Lark: chưa có token nguồn dữ liệu — nhập ID/URL folder, Base hoặc wiki trong 'Sửa thông tin' (hoặc cấu hình FolderToken toàn cục trong cấu hình hệ thống (mục Integrations)) rồi đồng bộ lại.");

        var resolved = await ResolveSourceAsync(connection, source, ct);
        return resolved.Kind switch
        {
            LarkSourceKind.Folder => await DiscoverFolderAsync(connection, resolved.Token, resolved.Files!, ct),
            LarkSourceKind.Base => await DiscoverBaseAsync(connection, resolved, ct),
            _ => await DiscoverSheetAsync(connection, resolved.Token, resolved.Title ?? resolved.Token, ct),
        };
    }

    private async Task<IReadOnlyList<DiscoveredDataset>> DiscoverFolderAsync(
        Connection connection, string folderToken, IReadOnlyList<LarkFileInfo> files, CancellationToken ct)
    {
        var includeSheets = connection.IncludeSheets ?? Settings.IncludeSheets;

        var discovered = new List<DiscoveredDataset>();

        foreach (var file in files)
        {
            try
            {
                if (file.Type == "bitable")
                {
                    var tables = await _client.ListBitableTablesAsync(connection, file.Token, ct);
                    discovered.AddRange(BaseDatasets(file.Token, file.Name, tables));
                }
                else if (file.Type == "sheet" && includeSheets)
                {
                    discovered.AddRange(await DiscoverSheetAsync(connection, file.Token, file.Name, ct));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lark: bỏ qua file {File} ({Token}) do lỗi khi đọc cấu trúc.", file.Name, file.Token);
            }
        }

        if (discovered.Count == 0)
            _logger.LogWarning("Lark: folder {FolderToken} không trả về dataset nào (Base/Sheet).", folderToken);

        return discovered;
    }

    private async Task<IReadOnlyList<DiscoveredDataset>> DiscoverBaseAsync(Connection connection, ResolvedSource source, CancellationToken ct)
    {
        var discovered = BaseDatasets(source.Token, await BaseNameAsync(connection, source, ct), source.Tables!);
        if (discovered.Count == 0)
            _logger.LogWarning("Lark: Base {BaseToken} không có bảng nào.", source.Token);
        return discovered;
    }

    private static List<DiscoveredDataset> BaseDatasets(string baseToken, string baseName, IReadOnlyList<LarkTableInfo> tables)
        => tables.Select(table => new DiscoveredDataset(
                Code: $"{BitableRefPrefix}_{baseToken}_{table.TableId}",
                Name: $"{baseName} / {table.Name}",
                Kind: "lark_table",
                ExternalRef: $"{BitableRefPrefix}:{baseToken}:{table.TableId}"))
            .ToList();

    private async Task<IReadOnlyList<DiscoveredDataset>> DiscoverSheetAsync(
        Connection connection, string spreadsheetToken, string name, CancellationToken ct)
    {
        var tabs = await _client.ListSheetTabsAsync(connection, spreadsheetToken, ct);
        return tabs.Select(tab => new DiscoveredDataset(
                Code: $"{SheetRefPrefix}_{spreadsheetToken}_{tab.SheetId}",
                Name: $"{name} / {tab.Title}",
                Kind: "lark_sheet",
                ExternalRef: $"{SheetRefPrefix}:{spreadsheetToken}:{tab.SheetId}:{tab.RowCount}"))
            .ToList();
    }

    private sealed record ResolvedSource(
        LarkSourceKind Kind,
        string Token,
        string? Title,
        IReadOnlyList<LarkFileInfo>? Files = null,
        IReadOnlyList<LarkTableInfo>? Tables = null);

    private async Task<ResolvedSource> ResolveSourceAsync(Connection connection, LarkSourceRef source, CancellationToken ct)
    {
        switch (source.Kind)
        {
            case LarkSourceKind.Folder:
                return new ResolvedSource(LarkSourceKind.Folder, source.Token, null,
                    Files: await _client.ListFolderRecursiveAsync(connection, source.Token, Settings.MaxFolderDepth, ct));
            case LarkSourceKind.Base:
                return await ResolveBaseAsync(connection, source.Token, null, ct);
            case LarkSourceKind.Sheet:
                return new ResolvedSource(LarkSourceKind.Sheet, source.Token, null);
            case LarkSourceKind.Wiki:
                return await ResolveWikiAsync(connection, source.Token, ct);
        }

        LarkApiException folderError;
        try
        {
            return new ResolvedSource(LarkSourceKind.Folder, source.Token, null,
                Files: await _client.ListFolderRecursiveAsync(connection, source.Token, Settings.MaxFolderDepth, ct));
        }
        catch (LarkApiException ex)
        {
            folderError = ex;
        }

        LarkApiException baseError;
        try
        {
            return new ResolvedSource(LarkSourceKind.Base, source.Token, null,
                Tables: await _client.ListBitableTablesAsync(connection, source.Token, ct));
        }
        catch (LarkApiException ex)
        {
            baseError = ex;
        }

        LarkWikiNode node;
        try
        {
            node = await _client.GetWikiNodeAsync(connection, source.Token, ct);
        }
        catch (LarkApiException)
        {
            throw new LarkApiException(DescribeSourceError(folderError, baseError));
        }
        return await FromWikiNodeAsync(connection, node, ct);
    }

    private async Task<ResolvedSource> ResolveBaseAsync(Connection connection, string baseToken, string? title, CancellationToken ct)
    {
        try
        {
            return new ResolvedSource(LarkSourceKind.Base, baseToken, title,
                Tables: await _client.ListBitableTablesAsync(connection, baseToken, ct));
        }
        catch (LarkApiException ex) when (AccessHint(ex) is { } hint)
        {
            throw new LarkApiException($"{hint} ({ex.Message})");
        }
    }

    private async Task<ResolvedSource> ResolveWikiAsync(Connection connection, string wikiToken, CancellationToken ct)
    {
        LarkWikiNode node;
        try
        {
            node = await _client.GetWikiNodeAsync(connection, wikiToken, ct);
        }
        catch (LarkApiException ex)
        {
            throw new LarkApiException(
                "Lark: không đọc được trang wiki — bật quyền 'wiki:wiki:readonly' cho ứng dụng trong Lark Developer Console rồi bấm Kết nối lại, "
                + $"và kiểm tra tài khoản đã kết nối xem được trang wiki này. ({ex.Message})");
        }
        return await FromWikiNodeAsync(connection, node, ct);
    }

    private async Task<ResolvedSource> FromWikiNodeAsync(Connection connection, LarkWikiNode node, CancellationToken ct)
        => node.ObjType switch
        {
            "bitable" => await ResolveBaseAsync(connection, node.ObjToken, node.Title, ct),
            "sheet" => new ResolvedSource(LarkSourceKind.Sheet, node.ObjToken, node.Title),
            _ => throw new LarkApiException(
                $"Lark: trang wiki '{node.Title ?? node.ObjToken}' là tài liệu loại '{node.ObjType}' — chỉ hỗ trợ wiki chứa Base hoặc Sheet."),
        };

    private async Task<string> BaseNameAsync(Connection connection, ResolvedSource source, CancellationToken ct)
        => source.Title ?? await TryGetBaseNameAsync(connection, source.Token, ct) ?? source.Token;

    public async Task<FetchResult> FetchAsync(
        Connection connection,
        DiscoveredDataset dataset,
        Dictionary<string, object?>? cursor,
        int maxRows,
        CancellationToken ct = default)
    {
        var parts = (dataset.ExternalRef ?? string.Empty).Split(':');
        if (parts.Length >= 3 && parts[0] == BitableRefPrefix)
            return await FetchBitableAsync(connection, parts[1], parts[2], cursor, maxRows, ct);

        if (parts.Length >= 3 && parts[0] == SheetRefPrefix)
        {
            var knownRowCount = parts.Length >= 4 && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : 0;
            return await FetchSheetAsync(connection, parts[1], parts[2], knownRowCount, cursor, maxRows, ct);
        }

        throw new InvalidOperationException($"Lark dataset reference không hợp lệ: '{dataset.ExternalRef}'.");
    }

    private async Task<FetchResult> FetchBitableAsync(
        Connection connection, string appToken, string tableId, Dictionary<string, object?>? cursor, int maxRows, CancellationToken ct)
    {
        var pageToken = CursorValues.GetString(cursor, "page_token");
        var data = await _client.ListRecordsAsync(connection, appToken, tableId, pageToken, Math.Min(maxRows, Settings.PageSize), ct);

        var records = new List<FetchedRecord>();
        if (data.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray())
            {
                var recordId = item.TryGetProperty("record_id", out var idElement) ? idElement.GetString() : null;
                if (string.IsNullOrWhiteSpace(recordId))
                    continue;

                var payload = item.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Object
                    ? JsonValueConverter.ToDictionary(fields)
                    : new Dictionary<string, object?>();

                records.Add(new FetchedRecord(recordId!, payload));
            }
        }

        var hasMore = data.TryGetProperty("has_more", out var hasMoreElement) && hasMoreElement.ValueKind == JsonValueKind.True;
        var nextPageToken = hasMore && data.TryGetProperty("page_token", out var tokenElement) ? tokenElement.GetString() : null;
        var nextCursor = string.IsNullOrWhiteSpace(nextPageToken)
            ? null
            : new Dictionary<string, object?> { ["page_token"] = nextPageToken };

        return new FetchResult(records, nextCursor, nextCursor is not null);
    }

    private async Task<FetchResult> FetchSheetAsync(
        Connection connection,
        string spreadsheetToken,
        string sheetId,
        int knownRowCount,
        Dictionary<string, object?>? cursor,
        int maxRows,
        CancellationToken ct)
    {
        var startRow = CursorValues.GetInt(cursor, "start_row") ?? 1;
        var pageRows = Math.Max(1, Math.Min(maxRows, Math.Min(Settings.PageSize, MaxSheetRowsPerFetch)));

        var endRow = startRow + pageRows - 1;
        if (knownRowCount > 0)
            endRow = Math.Min(endRow, knownRowCount);
        if (endRow < startRow)
            return new FetchResult([]);

        List<object?>? header;
        List<List<object?>> dataRows;
        int firstDataRowNumber;

        if (startRow == 1)
        {
            var rows = await ReadRowsAsync(connection, spreadsheetToken, sheetId, 1, endRow, ct);
            header = rows.Count > 0 ? rows[0] : null;
            dataRows = rows.Count > 1 ? rows.Skip(1).ToList() : [];
            firstDataRowNumber = 2;
        }
        else
        {
            var headerRows = await ReadRowsAsync(connection, spreadsheetToken, sheetId, 1, 1, ct);
            header = headerRows.Count > 0 ? headerRows[0] : null;
            dataRows = await ReadRowsAsync(connection, spreadsheetToken, sheetId, startRow, endRow, ct);
            firstDataRowNumber = startRow;
        }

        var records = new List<FetchedRecord>(dataRows.Count);
        for (var index = 0; index < dataRows.Count; index++)
        {
            var rowNumber = firstDataRowNumber + index;
            records.Add(new FetchedRecord($"{sheetId}#{rowNumber}", BuildRowPayload(header, dataRows[index])));
        }

        var expectedDataRows = startRow == 1 ? Math.Max(0, endRow - 1) : endRow - startRow + 1;
        var lastRow = dataRows.Count > 0 ? firstDataRowNumber + dataRows.Count - 1 : startRow - 1;
        var hasMore = dataRows.Count > 0
                      && dataRows.Count >= expectedDataRows
                      && (knownRowCount <= 0 || lastRow < knownRowCount);

        var nextCursor = hasMore
            ? new Dictionary<string, object?> { ["start_row"] = lastRow + 1 }
            : null;

        return new FetchResult(records, nextCursor, nextCursor is not null);
    }

    private async Task<List<List<object?>>> ReadRowsAsync(Connection connection, string spreadsheetToken, string sheetId, int startRow, int endRow, CancellationToken ct)
    {
        var range = $"{sheetId}!A{startRow}:{SheetLastColumn}{endRow}";
        var data = await _client.ReadSheetRangeAsync(connection, spreadsheetToken, range, ct);

        var rows = new List<List<object?>>();
        if (data.TryGetProperty("valueRange", out var valueRange)
            && valueRange.ValueKind == JsonValueKind.Object
            && valueRange.TryGetProperty("values", out var values)
            && values.ValueKind == JsonValueKind.Array)
        {
            foreach (var row in values.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Array)
                    continue;
                rows.Add(row.EnumerateArray().Select(JsonValueConverter.ToClr).ToList());
            }
        }

        return rows;
    }

    private static Dictionary<string, object?> BuildRowPayload(List<object?>? header, List<object?> row)
    {
        var payload = new Dictionary<string, object?>();
        var usedKeys = new HashSet<string>(StringComparer.Ordinal);

        for (var column = 0; column < row.Count; column++)
        {
            var key = header is not null && column < header.Count ? HeaderText(header[column]) : null;
            if (string.IsNullOrWhiteSpace(key))
                key = $"col_{column + 1}";

            if (!usedKeys.Add(key!))
            {
                var suffix = 2;
                var candidate = $"{key}_{suffix}";
                while (!usedKeys.Add(candidate))
                    candidate = $"{key}_{++suffix}";
                key = candidate;
            }

            payload[key!] = row[column];
        }

        return payload;
    }

    private static string? HeaderText(object? cell) => cell switch
    {
        null => null,
        string text => text,
        _ => Convert.ToString(cell, CultureInfo.InvariantCulture),
    };

    private LarkSourceRef? ResolveSourceRef(Connection connection)
    {
        if (!string.IsNullOrWhiteSpace(connection.SourceToken))
            return Parse(connection.SourceToken);

        var credentialRef = connection.CredentialRef ?? string.Empty;
        if (credentialRef.StartsWith("fld", StringComparison.OrdinalIgnoreCase))
            return new LarkSourceRef(LarkSourceKind.Folder, credentialRef);

        return string.IsNullOrWhiteSpace(Settings.FolderToken) ? null : Parse(Settings.FolderToken);

        static LarkSourceRef Parse(string value)
            => LarkSourceRef.TryParse(value, out var source, out _) ? source! : new LarkSourceRef(LarkSourceKind.Unknown, value.Trim());
    }

    private async Task<string?> TryGetBaseNameAsync(Connection connection, string baseToken, CancellationToken ct)
    {
        try
        {
            return await _client.GetBitableAppNameAsync(connection, baseToken, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Lark: không lấy được tên Base {BaseToken}.", baseToken);
            return null;
        }
    }

    private static string? AccessHint(LarkApiException error)
    {
        if (error.Message.Contains("91403", StringComparison.Ordinal))
            return "Lark: tài liệu tìm thấy nhưng chưa được cấp quyền truy cập — hãy chia sẻ Base cho tài khoản đã kết nối (hoặc thêm ứng dụng vào Base để dùng quyền app), rồi bấm Kết nối lại nếu phiên đã hết hạn.";
        if (error.Message.Contains("91402", StringComparison.Ordinal))
            return "Lark: không tìm thấy Base — kiểm tra lại ID/URL trong 'Sửa thông tin'.";
        if (error.Message.Contains("9999166", StringComparison.Ordinal))
            return "Lark: access token không hợp lệ hoặc đã hết hạn — bấm Kết nối lại rồi kiểm tra tiếp.";
        return null;
    }

    private static string DescribeSourceError(LarkApiException folderError, LarkApiException baseError)
    {
        if (baseError.Message.Contains("91403", StringComparison.Ordinal))
            return "Lark: tài liệu tìm thấy nhưng chưa được cấp quyền truy cập — hãy chia sẻ Base/folder cho tài khoản đã kết nối (hoặc thêm ứng dụng vào Base để dùng quyền app), rồi bấm Kết nối lại nếu phiên đã hết hạn. "
                   + $"(folder: {folderError.Message} | base: {baseError.Message})";

        if (baseError.Message.Contains("91402", StringComparison.Ordinal))
            return "Lark: token nguồn không phải folder Lark Drive hợp lệ cũng không phải Lark Base — kiểm tra lại token trong 'Sửa thông tin' (hoặc FolderToken toàn cục trong Cài đặt). "
                   + $"(folder: {folderError.Message} | base: {baseError.Message})";

        if (baseError.Message.Contains("9999166", StringComparison.Ordinal))
            return "Lark: access token không hợp lệ hoặc đã hết hạn — bấm Kết nối lại rồi kiểm tra tiếp.";

        if (string.Equals(baseError.Message, folderError.Message, StringComparison.Ordinal))
            return folderError.Message;

        return $"Lark: không truy cập được nguồn (folder: {folderError.Message} | base: {baseError.Message})";
    }
}
