using System.Linq;
using System.Reflection;
using SkyCD.SDK.Attributes;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.Collections.Models;
using SkyCD.Plugin.Feature.Collections.Exceptions;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Testing;
using Xunit;

namespace SkyCD.Plugin.Feature.Collections.Tests;

public sealed class CollectionStoreTests
{
    [Fact]
    public void StaticCollectionsHaveNoRequiredPlugin() =>
        Assert.Empty(typeof(CollectionsPlugin).Assembly.GetCustomAttributes<RequiredPluginAttribute>());

    [Fact]
    public async Task StaticMembershipAndRenamingPersistWithoutDeletingEntries()
    {
        var token = TestContext.Current.CancellationToken;
        using var catalog = new InMemoryCatalogRepository([new("one", "Document", CatalogItemKind.File), new("two", "Photo", CatalogItemKind.File)]);
        var store = new CollectionStore(catalog);
        var collection = Assert.IsType<CollectionDefinition>(await store.CreateAsync("Favorites", token));
        await store.SetMembershipAsync(collection.Id, ["one", "one", "two", "missing"], true, token);
        await store.PruneMissingAsync(collection.Id, token);
        await store.RenameAsync(collection.Id, "Changed", token);
        var persisted = Assert.Single(new CollectionStore(catalog).Definitions);
        Assert.Equal(collection.Id, persisted.Id);
        Assert.Equal("Changed", persisted.Name);
        Assert.Equal(["one", "two"], persisted.EntryIds);
        await store.SetMembershipAsync(collection.Id, ["one"], false, token);
        Assert.Equal("two", Assert.Single((await store.ResolveAsync(Assert.Single(store.Definitions), token))).Id);
        await store.DeleteAsync(collection.Id, token);
        Assert.Empty(store.Definitions);
        Assert.Equal(2, catalog.Items.Count());
    }

    [Fact]
    public async Task NamesAreUniqueAndNonempty()
    {
        var token = TestContext.Current.CancellationToken;
        using var catalog = new InMemoryCatalogRepository();
        var store = new CollectionStore(catalog);
        await store.CreateAsync("Favorite", token);
        await Assert.ThrowsAsync<CollectionStoreException>(() => store.CreateAsync(" favorite ", token));
        await Assert.ThrowsAsync<CollectionStoreException>(() => store.CreateAsync(" ", token));
    }

}
