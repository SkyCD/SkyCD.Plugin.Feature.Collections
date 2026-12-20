using System.Collections.Generic;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;

namespace SkyCD.Plugin.Feature.Collections.Models;

internal static class QuickFindContext
{
    public static AdvancedCatalogQuery? Read(IReadOnlyDictionary<string, string>? properties)
    {
        if (properties is null || !properties.TryGetValue("QuickFindQuery", out var text) || string.IsNullOrWhiteSpace(text)) return null;
        var wholeCatalog = properties.TryGetValue("QuickFindWholeCatalog", out var whole) && bool.TryParse(whole, out var enabled) && enabled;
        properties.TryGetValue("QuickFindRootId", out var rootId);
        return new AdvancedCatalogQuery
        {
            Version = wholeCatalog ? 1 : AdvancedCatalogQuery.CurrentVersion,
            Scope = wholeCatalog ? new() : new CatalogQueryScope { RootId = rootId ?? string.Empty, IncludeDescendants = false, ImmediateChildrenOnly = true },
            SortKey = wholeCatalog ? AdvancedFindSortKey.FullPath : AdvancedFindSortKey.Name,
            Root = new CatalogQueryGroup
            {
                Predicates = [new AdvancedCatalogPredicate
                {
                    Field = wholeCatalog ? AdvancedCatalogField.QuickFind : AdvancedCatalogField.Name,
                    Operator = AdvancedCatalogOperator.Contains,
                    Value = text.Trim()
                }]
            }
        };
    }
}
