using System.Collections.Generic;

namespace AppCore.Application.DTOs
{
    public class ImportSetting
    {
        public string? SheetName { get; set; }

        public List<int>? Columns { get; set; }

        public List<string>? ColumnNames { get; set; }

        public int HeaderRowCount { get; set; } = 1;

        public int StartColumn { get; set; }

        public int ColumnCount { get; set; }

        public int DataStartRow { get; set; }

        public bool SkipEmptyRows { get; set; } = true;

        public string CsvSeparator { get; set; } = ",";

        public string? DateFormat { get; set; }

        public bool TrimWhitespace { get; set; } = true;
    }
}
