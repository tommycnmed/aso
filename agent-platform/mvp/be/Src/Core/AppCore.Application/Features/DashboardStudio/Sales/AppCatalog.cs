using System.Collections.Generic;

namespace AppCore.Application.Features.DashboardStudio.Sales;

public sealed record AppCatalog(
    string ShortName,
    string Tag,
    string AppCode,
    string AppName,
    string AppIcon,
    string AppDescription,
    string Department,
    int SortOrder,
    IReadOnlyList<SalesDatasetSpec> Datasets,
    IReadOnlyList<SalesModelSpec> Models,
    IReadOnlyList<SalesWidgetSpec> Widgets,
    IReadOnlyList<SalesPageSpec> Pages,
    IReadOnlyList<SalesMenuSpec> Menu);
