using System.Collections.Generic;

namespace SkyCD.Plugin.Feature.Collections.Models;

public sealed class CollectionCatalogData
{
    public List<CollectionDefinition> Collections { get; set; } = [];
}
