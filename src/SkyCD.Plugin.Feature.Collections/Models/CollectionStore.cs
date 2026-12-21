using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.Collections.Capabilities;
using SkyCD.Plugin.Feature.Collections.Exceptions;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;

namespace SkyCD.Plugin.Feature.Collections.Models;

internal sealed class CollectionStore(ICatalog catalog) : ICollectionStore
{
    public const string PropertyKey = "skycd.virtual_collections";
    public bool SupportsManualMembership => true;

    public IReadOnlyList<CollectionDefinition> Definitions
    {
        get
        {
            if (!catalog.Properties.TryGetValue(PropertyKey, out var value)) return [];
            var data = value as CollectionCatalogData ?? JsonSerializer.SerializeToElement(value, JsonSerializerOptions.Web)
                .Deserialize<CollectionCatalogData>(JsonSerializerOptions.Web);
            return (data?.Collections ?? []).OrderBy(collection => collection.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    public async Task<CollectionDefinition?> CreateAsync(string name, CancellationToken token)
    {
        var definitions = Definitions;
        var collection = new CollectionDefinition(Guid.NewGuid().ToString("N"), ValidateName(name, definitions), []);
        await SaveAsync(definitions.Append(collection), token);
        return collection;
    }

    public Task RenameAsync(string id, string name, CancellationToken token) =>
        UpdateAsync(id, collection => collection with { Name = ValidateName(name, Definitions.Where(other => other.Id != id)) }, token);

    public Task DeleteAsync(string id, CancellationToken token) => SaveAsync(Definitions.Where(collection => collection.Id != id), token);

    public Task SetMembershipAsync(string id, IEnumerable<string> ids, bool add, CancellationToken token) =>
        UpdateAsync(id, collection =>
        {
            var next = add ? collection.EntryIds.Concat(ids) : collection.EntryIds.Except(ids, StringComparer.Ordinal);
            return collection with { EntryIds = Normalize(next) };
        }, token);

    public async Task PruneMissingAsync(string id, CancellationToken token)
    {
        var definition = Definitions.FirstOrDefault(collection => collection.Id == id)
            ?? throw new CollectionStoreException("The collection was not found.");
        var retained = new List<string>();
        foreach (var entryId in definition.EntryIds)
        {
            if (await catalog.Items.FindByIdAsync(entryId, token) is not null) retained.Add(entryId);
        }
        await UpdateAsync(id, collection => collection with { EntryIds = retained }, token);
    }

    public async Task<IReadOnlyList<CatalogItem>> ResolveAsync(CollectionDefinition definition, CancellationToken token)
    {
        var members = new List<CatalogItem>();
        foreach (var id in definition.EntryIds)
        {
            if (await catalog.Items.FindByIdAsync(id, token) is { } member) members.Add(member);
        }
        return members.OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private Task UpdateAsync(string id, Func<CollectionDefinition, CollectionDefinition> update, CancellationToken token)
    {
        var definitions = Definitions;
        if (!definitions.Any(collection => collection.Id == id)) throw new CollectionStoreException("The collection was not found.");
        return SaveAsync(definitions.Select(collection => collection.Id == id ? update(collection) : collection), token);
    }

    private async Task SaveAsync(IEnumerable<CollectionDefinition> definitions, CancellationToken token)
    {
        var hadPrevious = catalog.Properties.TryGetValue(PropertyKey, out var previous);
        catalog.Properties[PropertyKey] = new CollectionCatalogData { Collections = definitions.ToList() };
        try
        {
            await catalog.SaveAsync(token);
        }
        catch
        {
            if (hadPrevious) catalog.Properties[PropertyKey] = previous;
            else catalog.Properties.Remove(PropertyKey);
            throw;
        }
    }

    private static string ValidateName(string name, IEnumerable<CollectionDefinition> existing)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0) throw new CollectionStoreException("A collection name is required.");
        if (existing.Any(other => string.Equals(other.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
            throw new CollectionStoreException("A collection with that name already exists.");
        return trimmed;
    }

    private static string[] Normalize(IEnumerable<string> ids) => ids.Where(id => !string.IsNullOrWhiteSpace(id))
        .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
}
