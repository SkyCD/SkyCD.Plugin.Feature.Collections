using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Capabilities;
using SkyCD.Plugin.Feature.Collections.Exceptions;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Models;

namespace SkyCD.Plugin.Feature.Collections.Models;

internal sealed class CollectionStore(ICatalog catalog, ISavedCatalogSearchCapability search)
{
    public const string PropertyKey = "skycd.virtual_collections";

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

    public Task<AdvancedCatalogQuery?> EditQueryAsync(string? json, CancellationToken token) =>
        search.EditQueryAsync(json is null ? null : CatalogSearchQueryJson.Deserialize(json), token);

    public async Task<CollectionDefinition> CreateAsync(string name, AdvancedCatalogQuery? query, CancellationToken token)
    {
        var definitions = Definitions;
        var collection = new CollectionDefinition(Guid.NewGuid().ToString("N"), ValidateName(name, definitions), [],
            query is null ? null : CatalogSearchQueryJson.Serialize(query));
        await SaveAsync(definitions.Append(collection), token);
        return collection;
    }

    public async Task<CollectionDefinition> FindOrCreateSearchAsync(string baseName, AdvancedCatalogQuery query, CancellationToken token)
    {
        var json = CatalogSearchQueryJson.Serialize(query);
        var name = baseName;
        var count = 2;
        var definitions = Definitions;
        while (definitions.FirstOrDefault(collection => string.Equals(collection.Name, name, StringComparison.OrdinalIgnoreCase)) is { } existing)
        {
            if (existing.SavedQueryJson == json) return existing;
            name = $"{baseName} {count++}";
        }
        return await CreateAsync(name, query, token);
    }

    public Task RenameAsync(string id, string name, CancellationToken token) =>
        UpdateAsync(id, collection => collection with { Name = ValidateName(name, Definitions.Where(other => other.Id != id)) }, token);

    public Task DeleteAsync(string id, CancellationToken token) => SaveAsync(Definitions.Where(collection => collection.Id != id), token);

    public Task UpdateQueryAsync(string id, AdvancedCatalogQuery query, CancellationToken token) =>
        UpdateAsync(id, collection => collection.IsDynamic
            ? collection with { SavedQueryJson = CatalogSearchQueryJson.Serialize(query) }
            : throw new CollectionStoreException("Only dynamic collections have a saved query."), token);

    public Task SetMembershipAsync(string id, IEnumerable<string> ids, bool add, CancellationToken token) =>
        UpdateAsync(id, collection =>
        {
            if (collection.IsDynamic) throw new CollectionStoreException("Dynamic membership is evaluated from its query.");
            var next = add ? collection.EntryIds.Concat(ids) : collection.EntryIds.Except(ids, StringComparer.Ordinal);
            return collection with { EntryIds = Normalize(next) };
        }, token);

    public async Task PruneMissingAsync(string id, CancellationToken token)
    {
        var definition = Definitions.FirstOrDefault(collection => collection.Id == id)
            ?? throw new CollectionStoreException("The collection was not found.");
        if (definition.IsDynamic) throw new CollectionStoreException("Dynamic membership is evaluated from its query.");
        var retained = new List<string>();
        foreach (var entryId in definition.EntryIds)
        {
            if (await catalog.Items.FindByIdAsync(entryId, token) is not null) retained.Add(entryId);
        }
        await UpdateAsync(id, collection => collection with { EntryIds = retained }, token);
    }

    public async Task<IReadOnlyList<CatalogItem>> ResolveAsync(CollectionDefinition definition,
        IReadOnlyList<IDetailsColumn> columns, CancellationToken token)
    {
        if (definition.SavedQueryJson is not { } json)
        {
            var members = new List<CatalogItem>();
            foreach (var id in definition.EntryIds)
            {
                if (await catalog.Items.FindByIdAsync(id, token) is { } member) members.Add(member);
            }
            return members.OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        var snapshot = new List<CatalogItem>();
        await foreach (var item in catalog.Items.GetAll(token)) snapshot.Add(item);
        var query = CatalogSearchQueryJson.Deserialize(json);
        var matches = await Task.Run(() => search.Evaluate(snapshot, query, columns, token), token);
        var byId = snapshot.DistinctBy(item => item.Id, StringComparer.Ordinal).ToDictionary(item => item.Id, StringComparer.Ordinal);
        return matches.Where(match => byId.ContainsKey(match.Id)).Select(match => byId[match.Id]).ToArray();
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
