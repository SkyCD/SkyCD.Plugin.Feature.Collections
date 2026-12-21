using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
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
using SkyCD.SDK.Database.Catalog.Properties;
using SkyCD.SDK.UI.Menu;
using SkyCD.SDK.UI.Modal;
using SkyCD.SDK.UI.Toolbars;
using SkyCD.SDK.Localization;
using SkyCD.SDK.FileFormats;

namespace SkyCD.Plugin.Feature.Collections;

public sealed class CollectionsPlugin : IMenuPluginCapability, IModalPluginCapability, ICatalogPropertyModelProviderCapability, IToolbarCapability, ICollectionManagementCapability
{
    private const string Manage = "skycd.collections.manage";
    private const string Assign = "skycd.collections.assign";
    private readonly ICatalogCollection catalogs;
    private readonly ITranslationService text;
    private readonly IFileFormatService? fileFormats;

    public CollectionsPlugin(ICatalogCollection catalogs, ITranslationService text, IFileFormatService? fileFormats = null)
    {
        this.catalogs = catalogs;
        this.text = text;
        this.fileFormats = fileFormats;
        text.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(CollectionsPlugin).Assembly, "SkyCD.Plugin.Feature.Collections.Translations."));
    }

    public ModalDescriptor Modal => new(Manage, text.Get("collections.manage"), 800, 590);
    public IDictionary<string, Type> ItemPropertyModels => new Dictionary<string, Type>();
    public IDictionary<string, Type> CatalogPropertyModels => new Dictionary<string, Type> { [CollectionStore.PropertyKey] = typeof(CollectionCatalogData) };
    public IReadOnlyCollection<IPositionedMenuItem> MenuContributions => [CreateItem(Manage, text.Get("collections.manage"), "Tools", needsWritable: false)];
    public IReadOnlyCollection<IPositionedMenuItem> ContextMenuContributions =>
    [
        new PluginMenuItem("skycd.collections.menu", text.Get("collections.collections"))
        {
            Submenus = [CreateItem(Assign, text.Get("collections.assign"), needsWritable: true, needsSelection: true),
                CreateItem(Manage, text.Get("collections.manage"), needsWritable: false)]
        }
    ];

    private PluginMenuItem CreateItem(string id, string title, string location = "", bool needsWritable = false, bool needsSelection = false) =>
        new(id, title, location)
        {
            Enabled = (_, selection) => Task.FromResult((!needsWritable || fileFormats?.DefaultWritingFormatId is not null) && (!needsSelection || selection.Count > 0)),
            Run = (active, selection, token) => ExecuteAsync(id, active, selection, token)
        };

    public IReadOnlyList<IToolbar> Toolbars =>
        [new PluginToolbar("skycd.collections", text.Get("collections.collections"), 65,
            [CreateItem(Manage, text.Get("collections.manage"), needsWritable: false) with { Icon = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 16 16\"><path fill=\"#5487ac\" fill-rule=\"evenodd\" d=\"M0.5,4.5 L11.5,4.5 L11.5,15.5 L0.5,15.5 Z M4.5,0.5 L15.5,0.5 L15.5,11.5 L4.5,11.5 Z\"/></svg>"u8.ToArray() }])];

    private static Window? Owner => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public Task<ModalOpenResult> OpenModalAsync(ModalOpenRequest request, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Owner is not { } owner) return new ModalOpenResult { Success = false, Error = text.Get("collections.unavailable") };
            using var catalog = catalogs.Active;
            await ShowWindowAsync(owner, new CollectionStore(catalog), text.Get("collections.manage"), [], null, cancellationToken);
            return new ModalOpenResult { Success = true };
        });

    private async Task ExecuteAsync(string commandId, ICatalog activeCatalog, IReadOnlyCollection<CatalogItem> selectedItems, CancellationToken cancellationToken)
    {
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (Owner is not { } owner) return;
            var catalog = activeCatalog;
            await ShowWindowAsync(owner, new CollectionStore(catalog), text.Get("collections.manage"),
                selectedItems.Select(item => item.Id).ToArray(), null, cancellationToken);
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
