using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Capabilities;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Search;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Models;

namespace SkyCD.Plugin.Feature.Collections.Tests;

internal sealed class TestSearchService : ISavedCatalogSearchCapability
{
    public AdvancedCatalogQuery? EditedQuery { get; set; }
    public Task<AdvancedCatalogQuery?> EditQueryAsync(AdvancedCatalogQuery? initialQuery, CancellationToken cancellationToken) => Task.FromResult(EditedQuery);
    public IReadOnlyList<AdvancedSearchMatch> Evaluate(IReadOnlyList<CatalogItem> items, AdvancedCatalogQuery query,
        IReadOnlyList<IDetailsColumn> columns, CancellationToken cancellationToken) =>
        SavedCatalogSearch.Evaluate(items, query, columns, cancellationToken);
}
