using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SkyCD.Plugin.Feature.Collections.Models;

public sealed record CollectionDefinition(string Id, string Name, IReadOnlyList<string> EntryIds, string? SavedQueryJson = null)
{
    [JsonIgnore]
    public bool IsDynamic => SavedQueryJson is not null;
}
