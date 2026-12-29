using AppCore.Application.DTOs;
using AppCore.Application.Interfaces.InternalServices;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services;

public class ExportService : IExportService
{
    public Task<byte[]> ExportToXlsxAsync<T>(IEnumerable<T> data, string sheetName, List<ExportColumnSetting<T>> columnSettings)
    {
        var workbook = new XSSFWorkbook();
        var sheet = workbook.CreateSheet(string.IsNullOrWhiteSpace(sheetName) ? "Sheet1" : sheetName);

        var headerStyle = workbook.CreateCellStyle();
        var headerFont = workbook.CreateFont();
        headerFont.IsBold = true;
        headerFont.FontHeightInPoints = 11;
        headerStyle.SetFont(headerFont);
        headerStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.Grey25Percent.Index;
        headerStyle.FillPattern = FillPattern.SolidForeground;
        headerStyle.Alignment = HorizontalAlignment.Center;
        headerStyle.VerticalAlignment = VerticalAlignment.Center;
        headerStyle.BorderBottom = BorderStyle.Thin;
        headerStyle.BorderTop = BorderStyle.Thin;
        headerStyle.BorderLeft = BorderStyle.Thin;
        headerStyle.BorderRight = BorderStyle.Thin;

        var dataStyle = workbook.CreateCellStyle();
        dataStyle.BorderBottom = BorderStyle.Thin;
        dataStyle.BorderTop = BorderStyle.Thin;
        dataStyle.BorderLeft = BorderStyle.Thin;
        dataStyle.BorderRight = BorderStyle.Thin;

        var headerRow = sheet.CreateRow(0);
        for (int i = 0; i < columnSettings.Count; i++)
        {
            var cell = headerRow.CreateCell(i);
            cell.SetCellValue(columnSettings[i].HeaderName);
            cell.CellStyle = headerStyle;

            sheet.SetColumnWidth(i, columnSettings[i].Width * 256);
        }

        int rowIndex = 1;

        var columnStyles = new Dictionary<int, ICellStyle>();
        for (int i = 0; i < columnSettings.Count; i++)
        {
            var setting = columnSettings[i];
            var styleForCol = workbook.CreateCellStyle();
            styleForCol.CloneStyleFrom(dataStyle);
            styleForCol.WrapText = setting.WrapText;
            if (setting.Alignment.HasValue)
            {
                styleForCol.Alignment = setting.Alignment.Value;
            }

            if (!string.IsNullOrEmpty(setting.DataFormat))
            {
                var dataFormat = workbook.CreateDataFormat();
                styleForCol.DataFormat = dataFormat.GetFormat(setting.DataFormat);
            }
            columnStyles[i] = styleForCol;
        }

        foreach (var item in data)
        {
            var row = sheet.CreateRow(rowIndex);
            for (int i = 0; i < columnSettings.Count; i++)
            {
                var cell = row.CreateCell(i);
                cell.CellStyle = columnStyles[i];

                var value = columnSettings[i].ValueSelector(item);
                SetCellValue(cell, value);
            }
            rowIndex++;
        }

        using var ms = new MemoryStream();
        workbook.Write(ms, true);
        return Task.FromResult(ms.ToArray());
    }

    public Task<byte[]> ExportToCsvAsync<T>(IEnumerable<T> data, List<ExportColumnSetting<T>> columnSettings, string separator = ",")
    {
        var sb = new StringBuilder();

        var headers = new List<string>();
        foreach (var config in columnSettings)
        {
            headers.Add(EscapeCsvField(config.HeaderName, separator));
        }
        sb.AppendLine(string.Join(separator, headers));

        foreach (var item in data)
        {
            var rowData = new List<string>();
            foreach (var config in columnSettings)
            {
                var val = config.ValueSelector(item);
                string stringValue = "";

                if (val != null)
                {
                    if (val is DateTime dt && !string.IsNullOrEmpty(config.DataFormat))
                    {
                        stringValue = dt.ToString(config.DataFormat);
                    }
                    else if (val is IFormattable formattable && !string.IsNullOrEmpty(config.DataFormat))
                    {
                        stringValue = formattable.ToString(config.DataFormat, null);
                    }
                    else
                    {
                        stringValue = val.ToString() ?? "";
                    }
                }
                
                rowData.Add(EscapeCsvField(stringValue, separator));
            }
            sb.AppendLine(string.Join(separator, rowData));
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        
        var result = new byte[preamble.Length + bytes.Length];
        Array.Copy(preamble, result, preamble.Length);
        Array.Copy(bytes, 0, result, preamble.Length, bytes.Length);

        return Task.FromResult(result);
    }

    private void SetCellValue(ICell cell, object? value)
    {
        if (value == null)
        {
            cell.SetCellValue(string.Empty);
            return;
        }

        switch (value)
        {
            case string s:
                cell.SetCellValue(s);
                break;
            case int i:
                cell.SetCellValue(i);
                break;
            case long l:
                cell.SetCellValue(l);
                break;
            case double d:
                cell.SetCellValue(d);
                break;
            case decimal dec:
                cell.SetCellValue((double)dec);
                break;
            case DateTime dt:
                cell.SetCellValue(dt);
                break;
            case bool b:
                cell.SetCellValue(b);
                break;
            default:
                cell.SetCellValue(value.ToString());
                break;
        }
    }

    private string EscapeCsvField(string field, string separator)
    {
        if (string.IsNullOrEmpty(field))
            return string.Empty;

        bool containsQuote = field.Contains('\"');
        bool containsSeparator = field.Contains(separator);
        bool containsNewline = field.Contains('\r') || field.Contains('\n');

        if (containsQuote || containsSeparator || containsNewline)
        {
            field = field.Replace("\"", "\"\"");
            field = $"\"{field}\"";
        }

        return field;
    }
}
