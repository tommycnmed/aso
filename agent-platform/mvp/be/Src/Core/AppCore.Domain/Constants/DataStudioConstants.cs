using System.Collections.Generic;

namespace AppCore.Domain.Constants
{
    public static class DataTypes
    {
        public const string Text = "text";
        public const string Integer = "integer";
        public const string Decimal = "decimal";
        public const string Money = "money";
        public const string Percent = "percent";
        public const string Boolean = "boolean";
        public const string Date = "date";
        public const string DateTime = "datetime";
        public const string Enum = "enum";
        public const string Json = "json";
        public const string Array = "array";

        public static readonly IReadOnlySet<string> All = new HashSet<string>
        {
            Text, Integer, Decimal, Money, Percent, Boolean, Date, DateTime, Enum, Json, Array,
        };

        public static readonly IReadOnlySet<string> Numeric = new HashSet<string>
        {
            Integer, Decimal, Money, Percent,
        };
    }

    public static class DisplayTypes
    {
        public const string Person = "person";
        public const string Option = "option";
        public const string MultiOption = "multi_option";
        public const string Checkbox = "checkbox";
        public const string Currency = "currency";
        public const string Percent = "percent";
        public const string Progress = "progress";
        public const string Rating = "rating";
        public const string Attachment = "attachment";
        public const string Url = "url";
        public const string Email = "email";
        public const string Phone = "phone";
        public const string LinkRecord = "link_record";
        public const string CreatedTime = "created_time";
        public const string ModifiedTime = "modified_time";
        public const string CreatedBy = "created_by";
        public const string AutoNumber = "auto_number";

        public static readonly IReadOnlySet<string> All = new HashSet<string>
        {
            Person, Option, MultiOption, Checkbox, Currency, Percent, Progress, Rating, Attachment,
            Url, Email, Phone, LinkRecord, CreatedTime, ModifiedTime, CreatedBy, AutoNumber,
        };
    }

    public static class FieldRoles
    {
        public const string Time = "time";
        public const string Dimension = "dimension";
        public const string Measure = "measure";
        public const string Id = "id";
        public const string Attribute = "attribute";

        public static readonly IReadOnlySet<string> All = new HashSet<string>
        {
            Time, Dimension, Measure, Id, Attribute,
        };
    }

    public static class Aggregations
    {
        public const string Sum = "sum";
        public const string Avg = "avg";
        public const string Min = "min";
        public const string Max = "max";
        public const string Count = "count";
        public const string CountDistinct = "count_distinct";

        public static readonly IReadOnlySet<string> All = new HashSet<string>
        {
            Sum, Avg, Min, Max, Count, CountDistinct,
        };
    }

    public static class ModelStatuses
    {
        public const string Draft = "draft";
        public const string Published = "published";
        public const string Deprecated = "deprecated";
    }

    public static class StorageModes
    {
        public const string Virtual = "virtual";
        public const string Materialized = "materialized";
    }

    public static class CastErrorPolicies
    {
        public const string Null = "null";
        public const string Default = "default";
        public const string RejectRow = "reject_row";
    }
}
