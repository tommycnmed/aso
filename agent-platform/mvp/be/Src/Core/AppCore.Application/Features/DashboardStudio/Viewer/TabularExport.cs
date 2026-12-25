using AppCore.Application.Features.DashboardStudio.Dashboards;
using AppCore.Application.Features.DataStudio.Query;
using NPOI.SS.UserModel;
using NPOI.XSSF.Streaming;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.DashboardStudio.Viewer;

public static partial class TabularExport
{
    public const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string CsvContentType = "text/csv; charset=utf-8";

    public static byte[] ToXlsx(TabularResult result, string sheetName)
    {
        using var workbook = new SXSSFWorkbook(200);
        var sheet = workbook.CreateSheet(SheetName(sheetName));
        var bold = workbook.CreateFont();
        bold.IsBold = true;
        var header = workbook.CreateCellStyle();
        header.SetFont(bold);
        var format = workbook.CreateDataFormat();
        var dateStyle = workbook.CreateCellStyle();
        dateStyle.DataFormat = format.GetFormat("dd/mm/yyyy");
        var dateTimeStyle = workbook.CreateCellStyle();
        dateTimeStyle.DataFormat = format.GetFormat("dd/mm/yyyy hh:mm");
        var integerStyle = workbook.CreateCellStyle();
        integerStyle.DataFormat = format.GetFormat("#,##0");
        var decimalStyle = workbook.CreateCellStyle();
        decimalStyle.DataFormat = format.GetFormat("#,##0.00");

        var headerRow = sheet.CreateRow(0);
        for (var c = 0; c < result.Columns.Count; c++)
        {
            var cell = headerRow.CreateCell(c);
            cell.SetCellValue(result.Columns[c].Label);
            cell.CellStyle = header;
            sheet.SetColumnWidth(c, Math.Clamp(result.Columns[c].Label.Length + 6, 12, 60) * 256);
        }

        for (var r = 0; r < result.Rows.Count; r++)
        {
            var row = sheet.CreateRow(r + 1);
            var values = result.Rows[r];
            for (var c = 0; c < result.Columns.Count && c < values.Length; c++)
            {
                var value = Unwrap(values[c]);
                if (value is null)
                    continue;
                var cell = row.CreateCell(c);
                switch (value)
                {
                    case bool b:
                        cell.SetCellValue(b);
                        break;
                    case DateTime dt:
                        cell.SetCellValue(dt);
                        cell.CellStyle = dt.TimeOfDay == TimeSpan.Zero ? dateStyle : dateTimeStyle;
                        break;
                    case DateTimeOffset dto:
                        cell.SetCellValue(dto.ToOffset(TimeSpan.FromHours(7)).DateTime);
                        cell.CellStyle = dateTimeStyle;
                        break;
                    case DateOnly d:
                        cell.SetCellValue(d.ToDateTime(TimeOnly.MinValue));
                        cell.CellStyle = dateStyle;
                        break;
                    case IConvertible n when IsNumber(n):
                        var number = Convert.ToDouble(n, CultureInfo.InvariantCulture);
                        cell.SetCellValue(number);
                        cell.CellStyle = Math.Abs(number % 1) < 1e-9 ? integerStyle : decimalStyle;
                        break;
                    default:
                        cell.SetCellValue(Text(value));
                        break;
                }
            }
        }

        using var stream = new MemoryStream();
        workbook.Write(stream, leaveOpen: true);
        return stream.ToArray();
    }

    public static byte[] ToCsv(TabularResult result)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", result.Columns.Select(c => Escape(c.Label))));
        foreach (var row in result.Rows)
            sb.AppendLine(string.Join(",", result.Columns.Select((_, c) => Escape(c < row.Length ? CsvValue(Unwrap(row[c])) : ""))));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    public static string FileName(string dashboardCode, string title, string format, DateTimeOffset now)
    {
        var slug = UnsafeChars().Replace($"{dashboardCode}-{title}", "_").Trim('_', ' ');
        if (slug.Length > 80)
            slug = slug[..80];
        return $"{slug}-{now.ToOffset(TimeSpan.FromHours(7)):yyyyMMdd-HHmm}.{format}";
    }

    private static object? Unwrap(object? value) => value switch
    {
        JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
        JsonElement { ValueKind: JsonValueKind.Number } n => n.TryGetInt64(out var l) ? l : n.GetDouble(),
        JsonElement { ValueKind: JsonValueKind.True } => true,
        JsonElement { ValueKind: JsonValueKind.False } => false,
        JsonElement { ValueKind: JsonValueKind.String } s => s.GetString(),
        _ => value,
    };

    private static bool IsNumber(IConvertible value) => value.GetTypeCode() is TypeCode.Byte or TypeCode.SByte or TypeCode.Int16
        or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single
        or TypeCode.Double or TypeCode.Decimal;

    private static string Text(object value) => value is string s ? s : DashboardItemData.LabelOf(value);

    private static string CsvValue(object? value) => value switch
    {
        null => "",
        DateTime dt => dt.TimeOfDay == TimeSpan.Zero ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset dto => dto.ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        IFormattable f when value is IConvertible c && IsNumber(c) => f.ToString(null, CultureInfo.InvariantCulture),
        _ => Text(value),
    };

    private static string Escape(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]) && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    private static string SheetName(string name)
    {
        var clean = SheetUnsafeChars().Replace(name ?? "", " ").Trim();
        if (clean.Length == 0)
            clean = "Dữ liệu";
        return clean.Length > 31 ? clean[..31] : clean;
    }

    [GeneratedRegex(@"[^\p{L}\p{N}_-]+")]
    private static partial Regex UnsafeChars();

    [GeneratedRegex(@"[\[\]\*\?/\\:]")]
    private static partial Regex SheetUnsafeChars();
}
