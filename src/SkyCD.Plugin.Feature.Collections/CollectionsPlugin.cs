using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using SkyCD.Plugin.Feature.Collections.Models;
using SkyCD.Plugin.Feature.AdvancedSearch.Capabilities;
using SkyCD.SDK.Capabilities.Provisioning;
using SkyCD.Plugin.Feature.Collections.Views;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Menu;
using SkyCD.SDK.Capabilities.Modal;
using SkyCD.SDK.Capabilities.Toolbars;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Feature.Collections;

public sealed class CollectionsPlugin : IMenuPluginCapability, IModalPluginCapability, ICatalogPropertyModelProvider, IProvidesToolbar
{
    private const string Manage = "skycd.collections.manage";
    private const string SaveSearch = "skycd.collections.save-search";
    private const string Assign = "skycd.collections.assign";
    private readonly ICatalogCollection catalogs;
    private readonly IUserInterfaceService userInterface;
    private readonly ITranslationService text;
    private readonly IPluginServiceContainer services;

    public CollectionsPlugin(ICatalogCollection catalogs, IUserInterfaceService userInterface, ITranslationService text, IPluginServiceContainer services)
    {
        this.catalogs = catalogs;
        this.userInterface = userInterface;
        this.text = text;
        this.services = services;
        text.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(CollectionsPlugin).Assembly, "SkyCD.Plugin.Feature.Collections.Translations."));
    }

    public ModalDescriptor Modal => new(Manage, text.Get("collections.manage"), 800, 590);
    public IDictionary<string, Type> ItemPropertyModels => new Dictionary<string, Type>();
    public IDictionary<string, Type> CatalogPropertyModels => new Dictionary<string, Type> { [CollectionStore.PropertyKey] = typeof(CollectionCatalogData) };
    public IReadOnlyCollection<MenuContribution> MenuContributions =>
    [
        new(Manage, text.Get("collections.manage"), "Tools"),
        new(SaveSearch, text.Get("collections.save_search"), "Tools", RequiresWritableFormat: true) { CanExecute = context => context.HasCatalogEntries }
    ];
    public IReadOnlyCollection<MenuContribution> ContextMenuContributions =>
    [
        new(Assign, text.Get("collections.assign"), text.Get("collections.collections"), RequiresWritableFormat: true) { CanExecute = context => context.Selection.Count > 0 },
        new(Manage, text.Get("collections.manage"), text.Get("collections.collections")),
        new(SaveSearch, text.Get("collections.save_search"), text.Get("collections.collections"), RequiresWritableFormat: true)
    ];
    public IReadOnlyList<ToolbarContribution> Toolbars =>
        [new("skycd.collections", text.Get("collections.collections"), 65, [new(Manage, "ToolbarIcon.Collections"), new(SaveSearch, "ToolbarIcon.SaveSearchAsCollection")])];

    private static Window? Owner => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public Task<ModalOpenResult> OpenModalAsync(ModalOpenRequest request, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Owner is not { } owner) return new ModalOpenResult { Success = false, Error = text.Get("collections.unavailable") };
            using var catalog = catalogs.Active;
            await ShowWindowAsync(owner, new CollectionStore(catalog, GetSearchService()), [], null, cancellationToken);
            return new ModalOpenResult { Success = true };
        });

    public async Task ExecuteMenuCommandAsync(string commandId, MenuCommandContext context, CancellationToken cancellationToken = default)
    {
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Owner is not { } owner) return;
            using var catalog = catalogs.Active;
            var store = new CollectionStore(catalog, GetSearchService());
            string? selectedId = null;
            if (commandId == SaveSearch)
            {
                var query = QuickFindContext.Read(context.Properties);
                if (query is null)
                {
                    if (context.HostApi is { } hostApi) await hostApi.NotifyAsync(text.Get("collections.no_search"), cancellationToken);
                    return;
                }
                var name = text.Format("collections.search_name", context.Properties!["QuickFindQuery"]);
                selectedId = (await store.FindOrCreateSearchAsync(name, query, cancellationToken)).Id;
            }
            await ShowWindowAsync(owner, store, context.Selection.Select(item => item.Id).ToArray(), selectedId, cancellationToken);
        });
    }

    private ISavedCatalogSearchCapability GetSearchService() => services.GetService<ISavedCatalogSearchCapability>()
        ?? throw new InvalidOperationException("The Advanced Search plugin is unavailable.");

    private async Task ShowWindowAsync(Window owner, CollectionStore store, IReadOnlyList<string> selection, string? selectedId, CancellationToken token)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        var model = new CollectionsDialogViewModel(store, catalogs, userInterface, text, selection, lifetime.Token);
        var window = new CollectionsWindow { DataContext = model };
        model.ConfirmDelete = collection => new ConfirmWindow
        {
            DataContext = new ConfirmWindowModel(text.Get("collections.delete"), text.Format("collections.delete_confirm", collection.Name), text.Get("collections.cancel"), text.Get("collections.ok"))
        }.ShowDialog<bool>(window);
        model.CloseRequested += (_, _) => window.Close();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += async (_, _) => { if (!model.IsBusy && !model.IsRefreshing) await model.RefreshMembersAsync(); };
        using var cancellation = token.Register(() => Dispatcher.UIThread.Post(window.Close));
        await model.InitializeAsync(selectedId);
        timer.Start();
        try { await window.ShowDialog(owner); }
        finally { timer.Stop(); model.OnClosed(); lifetime.Cancel(); }
    }
}
