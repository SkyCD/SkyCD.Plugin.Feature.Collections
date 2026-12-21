using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkyCD.Plugin.Feature.Collections.Models;
using SkyCD.Plugin.Feature.Collections.Capabilities;
using SkyCD.Plugin.Feature.Collections.Views;
using SkyCD.SDK.Localization.AutomaticTranslation;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Testing;
using SkyCD.UI.Localization;
using Xunit;

namespace SkyCD.Plugin.Feature.Collections.Tests;

public sealed class CollectionsWindowTests
{
    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("lt")]
    public async Task ManagerShowsCollectionsAndMembersAtMinimumSize(string language)
    {
        var originalCulture = LocalizationService.Current.CurrentCulture;
        LocalizationService.Current.SetCulture(CultureInfo.GetCultureInfo(language));
        var token = TestContext.Current.CancellationToken;
        using var catalog = new InMemoryCatalogRepository([new("photo", "Lake photo.jpg", CatalogItemKind.File) { Path = "/Pictures/Lake photo.jpg" }]);
        var store = new CollectionStore(catalog);
        var favorite = Assert.IsType<CollectionDefinition>(await store.CreateAsync("Favorites", token));
        await store.CreateAsync("Family photos", token);
        await store.SetMembershipAsync(favorite.Id, ["photo"], true, token);
        var model = new CollectionsDialogViewModel(store, new Catalogs(catalog), new Translations(), "Collections", ["photo"], token);
        await model.InitializeAsync(favorite.Id);
        var window = new CollectionsWindow { DataContext = model, Width = 640, Height = 480 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, model.Collections.Count);
        Assert.Equal("photo", Assert.Single(model.Members).Id);
        Assert.All(window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.Classes.Contains("text-action")), button => Assert.True(button.Bounds.Width >= 90));
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var screenshot = Environment.GetEnvironmentVariable("SKYCD_COLLECTIONS_SCREENSHOT");
        if (language == "en" && !string.IsNullOrEmpty(screenshot)) frame.Save(screenshot, PngBitmapEncoderOptions.Default);
        window.Close();
        LocalizationService.Current.SetCulture(originalCulture);
    }

    [AvaloniaFact]
    public async Task ReusableManagerUsesProviderDefinedEditAndMembershipRules()
    {
        using var catalog = new InMemoryCatalogRepository();
        var store = new ExternalStore();
        var model = new CollectionsDialogViewModel(store, new Catalogs(catalog), new Translations(),
            "Provider collections", [], TestContext.Current.CancellationToken)
        { Name = "Saved search" };
        await model.CreateCommand.ExecuteAsync(null);
        Assert.True(model.CanEdit);
        Assert.False(model.IsStatic);
        await model.EditCommand.ExecuteAsync(null);
        Assert.True(store.Edited);
    }

    private sealed class ExternalStore : ICollectionStore
    {
        private readonly List<CollectionDefinition> definitions = [];
        public IReadOnlyList<CollectionDefinition> Definitions => definitions;
        public bool SupportsManualMembership => false;
        public bool CanEditDefinition => true;
        public bool Edited { get; private set; }
        public Task<CollectionDefinition?> CreateAsync(string name, CancellationToken cancellationToken)
        {
            var definition = new CollectionDefinition("external", name, []);
            definitions.Add(definition);
            return Task.FromResult<CollectionDefinition?>(definition);
        }
        public Task EditAsync(string id, CancellationToken cancellationToken) { Edited = true; return Task.CompletedTask; }
        public Task RenameAsync(string id, string name, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task DeleteAsync(string id, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<CatalogItem>> ResolveAsync(CollectionDefinition definition, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CatalogItem>>([]);
    }

    private sealed class Translations : ITranslationService
    {
        private readonly EmbeddedTranslationCatalog catalog = new(typeof(CollectionsPlugin).Assembly, "SkyCD.Plugin.Feature.Collections.Translations.");
        public Translations() => LocalizationService.Current.Register("skycd.collections", catalog.GetCatalog);
        public string Get(string key) => LocalizationService.Current.ForNamespace("skycd.collections").Get(key);
        public string Format(string key, params object[] arguments) => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
        public void RegisterCatalog(EmbeddedTranslationCatalog _) { }
        public IReadOnlyList<ConfiguredAutomaticTranslator> ConfiguredAutomaticTranslators => [];
        public Task<string> DoAutomaticTranslatationAsync(string serviceId, string text, string? langFrom, string langTo, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Catalogs(ICatalog catalog) : ICatalogCollection
    {
        private IQueryable<ICatalog> Query => new[] { catalog }.AsQueryable();
        public ICatalog Active => catalog;
        public ICatalog CreateTemporary() => throw new NotSupportedException();
        public ICatalog? FindById(string id) => id == catalog.Id ? catalog : null;
        public event EventHandler<ICatalog>? Changed { add { } remove { } }
        public Type ElementType => Query.ElementType;
        public Expression Expression => Query.Expression;
        public IQueryProvider Provider => Query.Provider;
        public IEnumerator<ICatalog> GetEnumerator() => Query.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
