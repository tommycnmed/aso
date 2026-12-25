using System.Collections.Generic;

namespace AppCore.Domain.Constants
{
    public static class WidgetTypes
    {
        public const string Kpi = "kpi";
        public const string Gauge = "gauge";
        public const string Line = "line";
        public const string Area = "area";
        public const string Bar = "bar";
        public const string Combo = "combo";
        public const string Pie = "pie";
        public const string Funnel = "funnel";
        public const string Scatter = "scatter";
        public const string Heatmap = "heatmap";
        public const string Treemap = "treemap";
        public const string Table = "table";
        public const string SummaryTable = "summary_table";
        public const string Pivot = "pivot";
        public const string List = "list";
        public const string Html = "html";
        public const string Text = "text";

        public static readonly IReadOnlySet<string> All = new HashSet<string>
        {
            Kpi, Gauge, Line, Area, Bar, Combo, Pie, Funnel, Scatter, Heatmap, Treemap,
            Table, SummaryTable, Pivot, List, Html, Text,
        };

        public static readonly IReadOnlySet<string> ModelOptional = new HashSet<string> { Html, Text };
    }

    public static class StudioStatuses
    {
        public const string Draft = "draft";
        public const string Published = "published";
        public const string Hidden = "hidden";
        public const string Archived = "archived";

        public static readonly IReadOnlySet<string> All = new HashSet<string> { Draft, Published, Hidden, Archived };
    }

    public static class DashboardItemTypes
    {
        public const string Widget = "widget";
        public const string Element = "element";
        public const string Filter = "filter";
        public const string FormEmbed = "form_embed";

        public static readonly IReadOnlySet<string> All = new HashSet<string> { Widget, Element, Filter, FormEmbed };
    }

    public static class ElementTypes
    {
        public static readonly IReadOnlySet<string> All = new HashSet<string>
        {
            "label", "rich_text", "banner", "image", "button", "link", "html", "iframe", "icon",
            "divider", "spacer", "section", "tabs",
        };
    }

    public static class MenuNodeTypes
    {
        public const string Group = "group";
        public const string Dashboard = "dashboard";
        public const string Form = "form";
        public const string Link = "link";

        public const int MaxLevel = 3;

        public static readonly IReadOnlySet<string> All = new HashSet<string> { Group, Dashboard, Form, Link };
    }

    public static class AppAccessModes
    {
        public const string Sharing = "sharing";
        public const string RolesOnly = "roles_only";

        public static readonly IReadOnlySet<string> All = new HashSet<string> { Sharing, RolesOnly };
    }
}
