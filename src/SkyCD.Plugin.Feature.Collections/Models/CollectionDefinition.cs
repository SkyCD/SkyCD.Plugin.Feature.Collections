using System.Collections.Generic;

namespace SkyCD.Plugin.Feature.Collections.Models;

/// <summary>Collection identity and explicit memberships, when supported by a collection source.</summary>
public sealed record CollectionDefinition(string Id, string Name, IReadOnlyList<string> EntryIds);
