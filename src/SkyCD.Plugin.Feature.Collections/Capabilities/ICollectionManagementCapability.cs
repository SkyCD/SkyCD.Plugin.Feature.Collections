using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities;

namespace SkyCD.Plugin.Feature.Collections.Capabilities;

/// <summary>Opens the Collections manager for a feature-provided collection source.</summary>
public interface ICollectionManagementCapability : IPluginCapability
{
    Task OpenManagerAsync(ICollectionStore store, string title, IReadOnlyList<string> selection,
        string? selectedId, CancellationToken cancellationToken);
}
