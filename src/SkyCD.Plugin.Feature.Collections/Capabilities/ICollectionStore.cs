using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.Collections.Models;
using SkyCD.SDK.Database.Catalog.Items;

namespace SkyCD.Plugin.Feature.Collections.Capabilities;

/// <summary>Provides collection definitions and operations to the shared collection manager.</summary>
public interface ICollectionStore
{
    IReadOnlyList<CollectionDefinition> Definitions { get; }
    bool SupportsManualMembership { get; }
    bool CanEditDefinition => false;
    Task<CollectionDefinition?> CreateAsync(string name, CancellationToken cancellationToken);
    Task RenameAsync(string id, string name, CancellationToken cancellationToken);
    Task DeleteAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogItem>> ResolveAsync(CollectionDefinition definition, CancellationToken cancellationToken);
    Task SetMembershipAsync(string id, IEnumerable<string> ids, bool add, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task PruneMissingAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task EditAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();
}
