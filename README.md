# SkyCD Collections

Create named static sets of catalog entries and dynamic collections evaluated from reusable Advanced Search queries. Collections are catalog properties and can be saved with native catalog formats. The plugin requires Advanced Search 0.2.0 or later and uses its declared plugin service to evaluate dynamic queries.

- Create a static collection by name, or a dynamic collection using the Advanced Search editor.
- Assign or remove selected catalog entries through the browser or tree context menu. Dynamic collections use the current catalog data and enabled details-column filters.
- Save the active Quick Find query as a collection from the Tools menu. The host supplies the query, current-folder ID, and scope through the ordinary plugin menu context.
- Manage collection names, memberships, missing entries, saved queries in the Advanced Search editor and navigation in the Collections window.

The `skycd.virtual_collections` catalog property is registered through `ICatalogPropertyModelProvider`. The Advanced Search plugin supplies the versioned query schema and the `ISavedCatalogSearchCapability` service through SkyCD’s plugin dependency container. Collection properties remain in the catalog when either feature is disabled.
