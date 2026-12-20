using System.Linq;
using System.Reflection;
using SkyCD.SDK.Attributes;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.AdvancedSearch.Models;
using SkyCD.Plugin.Feature.Collections.Models;
using SkyCD.Plugin.Feature.Collections.Exceptions;
using SkyCD.SDK.Models;
using SkyCD.Testing;
using Xunit;

namespace SkyCD.Plugin.Feature.Collections.Tests;

public sealed class CollectionStoreTests
{
    [Fact]
    public void DeclaresAdvancedSearchAsRequiredPlugin()
    {
        var dependency = Assert.Single(typeof(CollectionsPlugin).Assembly.GetCustomAttributes<RequiredPluginAttribute>());
        Assert.Equal("skycd.advanced-search", dependency.PluginId);
    }

    [Fact]
    public async Task StaticMembershipAndRenamingPersistWithoutDeletingEntries()
    {
        var token = TestContext.Current.CancellationToken;
        using var catalog = new InMemoryCatalogRepository([new("one", "Document", CatalogItemKind.File), new("two", "Photo", CatalogItemKind.File)]);
        var store = new CollectionStore(catalog, new TestSearchService());
        var collection = await store.CreateAsync("Favorites", null, token);
        await store.SetMembershipAsync(collection.Id, ["one", "one", "two", "missing"], true, token);
        await store.PruneMissingAsync(collection.Id, token);
        await store.RenameAsync(collection.Id, "Changed", token);
        var persisted = Assert.Single(new CollectionStore(catalog, new TestSearchService()).Definitions);
        Assert.Equal(collection.Id, persisted.Id);
        Assert.Equal("Changed", persisted.Name);
        Assert.Equal(["one", "two"], persisted.EntryIds);
        await store.SetMembershipAsync(collection.Id, ["one"], false, token);
        Assert.Equal("two", Assert.Single((await store.ResolveAsync(Assert.Single(store.Definitions), [], token))).Id);
        await store.DeleteAsync(collection.Id, token);
        Assert.Empty(store.Definitions);
        Assert.Equal(2, catalog.Items.Count());
    }

    [Fact]
    public async Task DynamicSearchPersistsAndReevaluatesChangedCatalog()
    {
        var token = TestContext.Current.CancellationToken;
        using var catalog = new InMemoryCatalogRepository([new("one", "Photo", CatalogItemKind.File), new("two", "Document", CatalogItemKind.File)]);
        var store = new CollectionStore(catalog, new TestSearchService());
        var query = new AdvancedCatalogQuery { Root = new CatalogQueryGroup { Predicates = [new AdvancedCatalogPredicate { Field = AdvancedCatalogField.Name, Operator = AdvancedCatalogOperator.Contains, Value = "Photo" }] } };
        var collection = await store.FindOrCreateSearchAsync("Photos", query, token);
        Assert.Equal(collection.Id, (await store.FindOrCreateSearchAsync("Photos", query, token)).Id);
        Assert.Equal("one", Assert.Single(await store.ResolveAsync(collection, [], token)).Id);
        await catalog.Items.UpsertAsync(new("three", "Another Photo", CatalogItemKind.File), token);
        Assert.Equal(2, (await store.ResolveAsync(collection, [], token)).Count);
        Assert.True(catalog.Properties.ContainsKey(CollectionStore.PropertyKey));
        Assert.True(Assert.Single(new CollectionStore(catalog, new TestSearchService()).Definitions).IsDynamic);
        await Assert.ThrowsAsync<CollectionStoreException>(() => store.SetMembershipAsync(collection.Id, ["two"], true, token));
        var replacement = query with { Root = new CatalogQueryGroup { Predicates = [new AdvancedCatalogPredicate { Field = AdvancedCatalogField.Name, Operator = AdvancedCatalogOperator.Contains, Value = "Document" }] } };
        await store.UpdateQueryAsync(collection.Id, replacement, token);
        Assert.Equal("two", Assert.Single(await store.ResolveAsync(Assert.Single(store.Definitions), [], token)).Id);
    }

    [Fact]
    public async Task NamesAreUniqueAndNonempty()
    {
        var token = TestContext.Current.CancellationToken;
        using var catalog = new InMemoryCatalogRepository();
        var store = new CollectionStore(catalog, new TestSearchService());
        await store.CreateAsync("Favorite", null, token);
        await Assert.ThrowsAsync<CollectionStoreException>(() => store.CreateAsync(" favorite ", null, token));
        await Assert.ThrowsAsync<CollectionStoreException>(() => store.CreateAsync(" ", null, token));
    }

    [Fact]
    public void QuickFindUsesWholeCatalogOrCurrentFolderScope()
    {
        var whole = QuickFindContext.Read(new System.Collections.Generic.Dictionary<string, string> { ["QuickFindQuery"] = "photo", ["QuickFindWholeCatalog"] = "true" });
        Assert.NotNull(whole);
        Assert.Null(whole.Scope.RootId);
        Assert.Equal(AdvancedCatalogField.QuickFind, Assert.Single(whole.Root.Predicates).Field);
        var folder = QuickFindContext.Read(new System.Collections.Generic.Dictionary<string, string> { ["QuickFindQuery"] = "photo", ["QuickFindRootId"] = "folder" });
        Assert.NotNull(folder);
        Assert.True(folder.Scope.ImmediateChildrenOnly);
        Assert.Equal("folder", folder.Scope.RootId);
        Assert.Equal(AdvancedCatalogField.Name, Assert.Single(folder.Root.Predicates).Field);
    }
}
