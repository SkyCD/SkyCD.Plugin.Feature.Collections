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
using SkyCD.Plugin.Feature.Collections.Capabilities;
using SkyCD.Plugin.Feature.Collections.Views;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Menu;
using SkyCD.SDK.Capabilities.Modal;
using SkyCD.SDK.Capabilities.Toolbars;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Feature.Collections;

public sealed class CollectionsPlugin : IMenuPluginCapability, IModalPluginCapability, ICatalogPropertyModelProvider, IProvidesToolbar, ICollectionManagementCapability
{
    private const string Manage = "skycd.collections.manage";
    private const string Assign = "skycd.collections.assign";
    private readonly ICatalogCollection catalogs;
    private readonly ITranslationService text;

    public CollectionsPlugin(ICatalogCollection catalogs, ITranslationService text)
    {
        this.catalogs = catalogs;
        this.text = text;
        text.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(CollectionsPlugin).Assembly, "SkyCD.Plugin.Feature.Collections.Translations."));
    }

    public ModalDescriptor Modal => new(Manage, text.Get("collections.manage"), 800, 590);
    public IDictionary<string, Type> ItemPropertyModels => new Dictionary<string, Type>();
    public IDictionary<string, Type> CatalogPropertyModels => new Dictionary<string, Type> { [CollectionStore.PropertyKey] = typeof(CollectionCatalogData) };
    public IReadOnlyCollection<MenuContribution> MenuContributions =>
    [
        new(Manage, text.Get("collections.manage"), "Tools")
    ];
    public IReadOnlyCollection<MenuContribution> ContextMenuContributions =>
    [
        new(Assign, text.Get("collections.assign"), text.Get("collections.collections"), RequiresWritableFormat: true) { CanExecute = context => context.Selection.Count > 0 },
        new(Manage, text.Get("collections.manage"), text.Get("collections.collections"))
    ];
    public IReadOnlyList<ToolbarContribution> Toolbars =>
        [new("skycd.collections", text.Get("collections.collections"), 65, [new(Manage, "ToolbarIcon.Collections")])];

    private static Window? Owner => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public Task<ModalOpenResult> OpenModalAsync(ModalOpenRequest request, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Owner is not { } owner) return new ModalOpenResult { Success = false, Error = text.Get("collections.unavailable") };
            using var catalog = catalogs.Active;
            await ShowWindowAsync(owner, new CollectionStore(catalog), text.Get("collections.manage"), [], null, cancellationToken);
            return new ModalOpenResult { Success = true };
        });

    public async Task ExecuteMenuCommandAsync(string commandId, MenuCommandContext context, CancellationToken cancellationToken = default)
    {
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Owner is not { } owner) return;
            using var catalog = catalogs.Active;
            await ShowWindowAsync(owner, new CollectionStore(catalog), text.Get("collections.manage"),
                context.Selection.Select(item => item.Id).ToArray(), null, cancellationToken);
        });
    }

    public Task OpenManagerAsync(ICollectionStore store, string title, IReadOnlyList<string> selection, string? selectedId, CancellationToken cancellationToken) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop ||
                (desktop.Windows.FirstOrDefault(window => window.IsActive) ?? desktop.MainWindow) is not { } owner) return;
            await ShowWindowAsync(owner, store, title, selection, selectedId, cancellationToken);
        });

    private async Task ShowWindowAsync(Window owner, ICollectionStore store, string title, IReadOnlyList<string> selection, string? selectedId, CancellationToken token)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        var model = new CollectionsDialogViewModel(store, catalogs, text, title, selection, lifetime.Token);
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
