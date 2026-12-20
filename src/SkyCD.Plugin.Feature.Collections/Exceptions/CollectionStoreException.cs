using System;

namespace SkyCD.Plugin.Feature.Collections.Exceptions;

public sealed class CollectionStoreException(string message) : InvalidOperationException(message);
