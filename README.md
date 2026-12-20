# SkyCD Collections

Create named static sets of catalog entries, assign and remove membership, rename, delete, prune missing references and navigate to catalog items. Static collection definitions are catalog-scoped SDK properties. This plugin requires no other feature plugins.

Other plugins can declare Collections as a required plugin and resolve `ICollectionManagementCapability` through `IPluginServiceContainer` to show the same collection manager using their own `ICollectionStore` implementation. The provider owns its definitions, membership calculation and any editing operation.
