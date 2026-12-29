using AppCore.Application.DTOs;
using AppCore.Application.Interfaces.InternalServices;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;
using NPOI.HSSF.UserModel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services;

public class ImportService : IImportService
{
    public async Task<List<Dictionary<string, string>>> ImportAsync(Stream stream, string fileName, ImportSetting? settings = null, CancellationToken cancellationToken = default)
    {
        if (stream == null || stream.Length == 0)
        {
            throw new ArgumentException("Stream is empty or null.");
        }

        settings ??= new ImportSetting();
        var extension = Path.GetExtension(fileName).ToLower();

        return extension switch
        {
            ".xlsx" or ".xls" => await ImportExcelAsync(stream, extension, settings, cancellationToken),
            ".csv" => await ImportCsvAsync(stream, settings, cancellationToken),
            _ => throw new NotSupportedException($"File extension {extension} is not supported.")
        };
    }

    private async Task<List<Dictionary<string, string>>> ImportExcelAsync(Stream stream, string extension, ImportSetting settings, CancellationToken cancellationToken = default)
    {
        var result = new List<Dictionary<string, string>>();
        
        MemoryStream memoryStream;
        if (stream is MemoryStream ms)
        {
            memoryStream = ms;
        }
        else
        {
            memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream, cancellationToken);
            memoryStream.Position = 0;
        }

        IWorkbook workbook;
        if (extension == ".xlsx")
            workbook = new XSSFWorkbook(memoryStream);
        else
            workbook = new HSSFWorkbook(memoryStream);

        ISheet sheet = null;
        if (!string.IsNullOrEmpty(settings.SheetName))
        {
            sheet = workbook.GetSheet(settings.SheetName);
            if (sheet == null)
            {
                throw new ArgumentException($"Sheet {settings.SheetName} not found in the Excel file.");
            }
        }
        else
        {
            sheet = workbook.GetSheetAt(0);
        }

        if (sheet.PhysicalNumberOfRows == 0)
            return result;

        List<string> columnNames;
        List<int> columnIndexes;
        
        if (settings.Columns != null && settings.Columns.Any())
        {
            columnIndexes = settings.Columns;
            
            if (settings.ColumnNames != null && settings.ColumnNames.Any())
            {
                columnNames = settings.ColumnNames;
            }
            else
            {
                var headerRow = sheet.GetRow(settings.HeaderRowCount - 1);
                columnNames = new List<string>();
                foreach (var colIndex in columnIndexes)
                {
                    if (headerRow != null)
                    {
                        var cell = headerRow.GetCell(colIndex);
                        var headerValue = GetCellValueAsString(cell).Trim();
                        columnNames.Add(string.IsNullOrEmpty(headerValue) ? $"Column{colIndex}" : headerValue);
                    }
                    else
                    {
                        columnNames.Add($"Column{colIndex}");
                    }
                }
            }
        }
        else if (settings.ColumnNames != null && settings.ColumnNames.Any())
        {
            columnNames = settings.ColumnNames;
            columnIndexes = new List<int>();
            int startCol = settings.StartColumn;
            int colCount = settings.ColumnCount > 0 ? settings.ColumnCount : columnNames.Count;
            for (int i = 0; i < colCount; i++)
            {
                columnIndexes.Add(startCol + i);
            }
        }
        else
        {
            var headerRow = sheet.GetRow(settings.HeaderRowCount - 1);
            if (headerRow == null)
                return result;

            columnNames = new List<string>();
            columnIndexes = new List<int>();
            
            int startCol = settings.StartColumn;
            int endCol = settings.ColumnCount > 0 
                ? startCol + settings.ColumnCount 
                : headerRow.LastCellNum;

            for (int i = startCol; i < endCol; i++)
            {
                var cell = headerRow.GetCell(i);
                var headerValue = GetCellValueAsString(cell).Trim();
                columnNames.Add(string.IsNullOrEmpty(headerValue) ? $"Column{i}" : headerValue);
                columnIndexes.Add(i);
            }
        }

        int dataStartRow = settings.DataStartRow > 0 
            ? settings.DataStartRow - 1
            : settings.HeaderRowCount;

        for (int i = dataStartRow; i <= sheet.LastRowNum; i++)
        {
            var row = sheet.GetRow(i);
            if (row == null) continue;

            var rowData = new Dictionary<string, string>();
            bool hasData = false;

            for (int j = 0; j < columnIndexes.Count; j++)
            {
                int colIndex = columnIndexes[j];
                
                string columnName = j < columnNames.Count 
                    ? columnNames[j] 
                    : $"Column{colIndex}";
                
                var cell = row.GetCell(colIndex);
                string cellValue = GetCellValueAsString(cell);
                
                if (!string.IsNullOrWhiteSpace(cellValue))
                {
                    hasData = true;
                }
                
                rowData[columnName] = cellValue;
            }

            if (hasData || !settings.SkipEmptyRows)
            {
                result.Add(rowData);
            }
        }

        return result;
    }

    private async Task<List<Dictionary<string, string>>> ImportCsvAsync(Stream stream, ImportSetting settings, CancellationToken cancellationToken = default)
    {
        var result = new List<Dictionary<string, string>>();
        using var reader = new StreamReader(stream);
        
        string[] headers = null;
        int rowIndex = 0;

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(line)) continue;

            var values = line.Split(new[] { settings.CsvSeparator }, StringSplitOptions.None);

            rowIndex++;

            if (rowIndex == settings.HeaderRowCount)
            {
                headers = values.Select(h => h.Trim('\"', ' ')).ToArray();
            }
            else if (rowIndex > settings.HeaderRowCount && headers != null)
            {
                var rowData = new Dictionary<string, string>();
                bool hasData = false;

                for (int i = 0; i < headers.Length; i++)
                {
                    string headerName = string.IsNullOrEmpty(headers[i]) ? $"Column{i}" : headers[i];
                    string cellValue = i < values.Length ? values[i].Trim('\"', ' ') : string.Empty;

                    if (!string.IsNullOrWhiteSpace(cellValue))
                    {
                        hasData = true;
                    }
                    rowData[headerName] = cellValue;
                }

                if (hasData)
                {
                    result.Add(rowData);
                }
            }
        }

        return result;
    }

    private string GetCellValueAsString(ICell cell)
    {
        if (cell == null) return string.Empty;

        try
        {
            return cell.CellType switch
            {
                CellType.String => cell.StringCellValue ?? string.Empty,
                CellType.Numeric => DateUtil.IsCellDateFormatted(cell) 
                                    ? (cell.DateCellValue?.ToString("yyyy-MM-dd HH:mm:ss") ?? string.Empty)
                                    : cell.NumericCellValue.ToString(),
                CellType.Boolean => cell.BooleanCellValue.ToString(),
                CellType.Formula => EvaluateFormula(cell),
                CellType.Blank => string.Empty,
                CellType.Unknown or CellType.Error => string.Empty,
                _ => string.Empty
            };
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private string EvaluateFormula(ICell cell)
    {
        try
        {
            var evaluator = cell.Sheet.Workbook.GetCreationHelper().CreateFormulaEvaluator();
            var value = evaluator.Evaluate(cell);
            
            return value.CellType switch
            {
                CellType.String => value.StringValue ?? string.Empty,
                CellType.Numeric => value.NumberValue.ToString(),
                CellType.Boolean => value.BooleanValue.ToString(),
                _ => string.Empty
            };
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    public List<T> ConvertTo<T>(List<Dictionary<string, string>> importData, int headerCount = 1) where T : new()
    {
        var result = new List<T>();
        if (importData == null || !importData.Any()) return result;

        var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                                  .Where(p => p.CanWrite)
                                  .OrderBy(p => p.MetadataToken)
                                  .ToList();

        if (!properties.Any()) return result;

        foreach (var dataRow in importData)
        {
            var item = new T();
            var cellValues = dataRow.Values.ToList();

            for (int i = 0; i < properties.Count; i++)
            {
                if (i >= cellValues.Count) break;

                string stringValue = cellValues[i];
                var prop = properties[i];
                
                if (string.IsNullOrWhiteSpace(stringValue)) continue;

                AssignValueToProperty(item, prop, stringValue);
            }
            
            result.Add(item);
        }

        return result;
    }

    private void AssignValueToProperty(object instance, PropertyInfo prop, string stringValue)
    {
        try
        {
            var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;

            if (targetType == typeof(string))
            {
                prop.SetValue(instance, stringValue);
            }
            else if (targetType == typeof(int))
            {
                if (int.TryParse(stringValue, out int intVal)) prop.SetValue(instance, intVal);
            }
            else if (targetType == typeof(long))
            {
                if (long.TryParse(stringValue, out long longVal)) prop.SetValue(instance, longVal);
            }
            else if (targetType == typeof(decimal))
            {
                if (decimal.TryParse(stringValue, out decimal decVal)) prop.SetValue(instance, decVal);
            }
            else if (targetType == typeof(double))
            {
                if (double.TryParse(stringValue, out double dVal)) prop.SetValue(instance, dVal);
            }
            else if (targetType == typeof(float))
            {
                if (float.TryParse(stringValue, out float fVal)) prop.SetValue(instance, fVal);
            }
            else if (targetType == typeof(bool))
            {
                if (bool.TryParse(stringValue, out bool bVal)) prop.SetValue(instance, bVal);
                else if (stringValue == "1") prop.SetValue(instance, true);
                else if (stringValue == "0") prop.SetValue(instance, false);
            }
            else if (targetType == typeof(DateTime))
            {
                if (DateTime.TryParse(stringValue, out DateTime dtVal)) prop.SetValue(instance, dtVal);
            }
            else if (targetType == typeof(Guid))
            {
                if (Guid.TryParse(stringValue, out Guid guidVal)) prop.SetValue(instance, guidVal);
            }
            else if (targetType.IsEnum)
            {
                if (Enum.TryParse(targetType, stringValue, true, out var enumVal)) prop.SetValue(instance, enumVal);
            }
        }
        catch 
        {
        }
    }
}
