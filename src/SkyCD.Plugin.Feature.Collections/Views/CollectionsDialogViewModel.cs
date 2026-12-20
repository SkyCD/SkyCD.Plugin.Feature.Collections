using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkyCD.Plugin.Feature.Collections.Models;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Models;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Feature.Collections.Views;

internal sealed partial class CollectionsDialogViewModel(CollectionStore store, ICatalogCollection catalogs,
    IUserInterfaceService userInterface, ITranslationService text, IReadOnlyList<string> selectedIds,
    CancellationToken token) : ObservableObject
{
    public string Title => text.Get("collections.manage");
    public string CollectionsLabel => text.Get("collections.collections");
    public string MembersLabel => text.Get("collections.members");
    public string CreateLabel => text.Get("collections.create");
    public string RenameLabel => text.Get("collections.rename");
    public string DeleteLabel => text.Get("collections.delete");
    public string AddLabel => text.Get("collections.add_selected");
    public string RemoveLabel => text.Get("collections.remove_member");
    public string RemoveSelectedLabel => text.Get("collections.remove_selected");
    public string NavigateLabel => text.Get("collections.navigate");
    public string CloseLabel => text.Get("collections.close");
    public string FilterLabel => text.Get("collections.filter");
    public string PruneLabel => text.Get("collections.prune");
    public string NewSearchLabel => text.Get("collections.new_search");
    public string UpdateQueryLabel => text.Get("collections.edit_query");
    public string NameLabel => text.Get("collections.name");

    public event EventHandler? CloseRequested;
    public Func<CollectionDefinition, Task<bool>>? ConfirmDelete { get; set; }
    private IReadOnlyList<CatalogItem> allMembers = [];
    private int refreshVersion;
    private bool closed;
    private bool loadingDefinitions;

    [ObservableProperty] private IReadOnlyList<CollectionDefinition> collections = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCollection))]
    [NotifyPropertyChangedFor(nameof(IsStatic))]
    [NotifyPropertyChangedFor(nameof(IsDynamic))]
    [NotifyPropertyChangedFor(nameof(CanAssign))]
    private CollectionDefinition? selectedCollection;
    [ObservableProperty] private IReadOnlyList<CatalogItem> members = [];
    [ObservableProperty][NotifyPropertyChangedFor(nameof(HasMember))] private CatalogItem? selectedMember;
    [ObservableProperty] private string name = string.Empty;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(HasMissingMembers))] private int missingMembers;
    [ObservableProperty] private bool isRefreshing;
    [ObservableProperty] private string renameTo = string.Empty;
    [ObservableProperty] private string filter = string.Empty;
    [ObservableProperty] private string statusText = string.Empty;
    [ObservableProperty] private bool isBusy;

    public bool HasCollection => SelectedCollection is not null;
    public bool IsStatic => SelectedCollection is { IsDynamic: false };
    public bool IsDynamic => SelectedCollection is { IsDynamic: true };
    public bool HasMember => SelectedMember is not null;
    public bool HasMissingMembers => MissingMembers > 0;
    public bool CanAssign => IsStatic && selectedIds.Count > 0;

    public async Task InitializeAsync(string? selectedId = null)
    {
        ReloadDefinitions(selectedId);
        await RefreshMembersAsync();
    }

    partial void OnSelectedCollectionChanged(CollectionDefinition? value)
    {
        RenameTo = value?.Name ?? string.Empty;
        allMembers = [];
        Members = [];
        MissingMembers = 0;
        if (!loadingDefinitions) _ = RefreshMembersAsync();
    }

    partial void OnFilterChanged(string value) => ApplyFilter();

    private void ReloadDefinitions(string? selectedId = null)
    {
        selectedId ??= SelectedCollection?.Id;
        loadingDefinitions = true;
        try
        {
            Collections = store.Definitions;
            SelectedCollection = Collections.FirstOrDefault(item => item.Id == selectedId) ?? Collections.FirstOrDefault();
        }
        finally { loadingDefinitions = false; }
    }

    public async Task RefreshMembersAsync()
    {
        var version = ++refreshVersion;
        if (closed || SelectedCollection is not { } current) return;
        IsRefreshing = true;
        try
        {
            var results = await store.ResolveAsync(current, userInterface.AvailableDetailsColumns, token);
            if (version != refreshVersion || closed) return;
            allMembers = results;
            ApplyFilter();
            MissingMembers = current.IsDynamic ? 0 : Math.Max(0, current.EntryIds.Count - results.Count);
            StatusText = MissingMembers == 0 ? text.Format("collections.members_count", results.Count, current.Name)
                : text.Format("collections.missing_count", results.Count, current.Name, MissingMembers);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception)
        {
            if (version == refreshVersion && !closed) StatusText = exception.Message;
        }
        finally { if (version == refreshVersion) IsRefreshing = false; }
    }

    private void ApplyFilter()
    {
        var selectedId = SelectedMember?.Id;
        Members = string.IsNullOrWhiteSpace(Filter) ? allMembers : allMembers.Where(item =>
            item.Name.Contains(Filter, StringComparison.OrdinalIgnoreCase) ||
            (item.Path?.Contains(Filter, StringComparison.OrdinalIgnoreCase) ?? false)).ToArray();
        SelectedMember = Members.FirstOrDefault(item => item.Id == selectedId);
    }

    private async Task MutateAsync(Func<Task> work)
    {
        if (IsBusy || closed) return;
        IsBusy = true;
        try
        {
            await work();
            ReloadDefinitions();
            await RefreshMembersAsync();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception) { StatusText = exception.Message; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private Task CreateAsync() => MutateAsync(async () =>
    {
        var created = await store.CreateAsync(Name, null, token);
        Name = string.Empty;
        ReloadDefinitions(created.Id);
    });

    [RelayCommand]
    private Task CreateSearchAsync()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            StatusText = text.Get("collections.name_required");
            return Task.CompletedTask;
        }
        return MutateAsync(async () =>
        {
            var query = await store.EditQueryAsync(null, token);
            if (query is null) return;
            var created = await store.CreateAsync(Name, query, token);
            Name = string.Empty;
            ReloadDefinitions(created.Id);
        });
    }

    [RelayCommand]
    private Task PruneAsync() => SelectedCollection is { IsDynamic: false } current
        ? MutateAsync(() => store.PruneMissingAsync(current.Id, token)) : Task.CompletedTask;

    [RelayCommand]
    private Task RenameAsync() => SelectedCollection is { } current
        ? MutateAsync(() => store.RenameAsync(current.Id, RenameTo, token)) : Task.CompletedTask;

    [RelayCommand]
    private Task DeleteAsync() => SelectedCollection is { } current ? MutateAsync(async () =>
    {
        if (ConfirmDelete is not null && await ConfirmDelete(current)) await store.DeleteAsync(current.Id, token);
    }) : Task.CompletedTask;

    [RelayCommand]
    private Task AddSelectedAsync() => SelectedCollection is { IsDynamic: false } current
        ? MutateAsync(() => store.SetMembershipAsync(current.Id, selectedIds, true, token)) : Task.CompletedTask;

    [RelayCommand]
    private Task RemoveSelectedAsync() => SelectedCollection is { IsDynamic: false } current
        ? MutateAsync(() => store.SetMembershipAsync(current.Id, selectedIds, false, token)) : Task.CompletedTask;

    [RelayCommand]
    private Task RemoveMemberAsync() => SelectedCollection is { IsDynamic: false } current && SelectedMember is { } member
        ? MutateAsync(() => store.SetMembershipAsync(current.Id, [member.Id], false, token)) : Task.CompletedTask;

    [RelayCommand]
    private Task UpdateQueryAsync() => SelectedCollection is { IsDynamic: true } current
        ? MutateAsync(async () =>
        {
            var query = await store.EditQueryAsync(current.SavedQueryJson, token);
            if (query is not null) await store.UpdateQueryAsync(current.Id, query, token);
        }) : Task.CompletedTask;

    [RelayCommand]
    private async Task NavigateAsync()
    {
        if (SelectedMember is { } item && await catalogs.SelectItemAsync(item.Id, token)) Close();
    }

    [RelayCommand]
    private void Close()
    {
        closed = true;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    public void OnClosed() => closed = true;
}
