# 0180. A screen title reads its own data (ESM v65)

A detail screen can use the returned item's name or number as its heading and breadcrumb without issuing another query. The author writes `title "Project" from data ProjectView.name` and keeps the existing `data ProjectView via query GetProject by projectId` declaration.

The fallback is required and can be literal text or a `$strings` reference. It remains the screen's name wherever there is no loaded item: before data arrives, when the value is missing or empty, and in static navigation and catalogs. The naming rule in [0112](0112-screen-title-and-shared-fallback-naming-rule.md) stays in force. The binding is only for the title used as the screen heading; a section heading on its own is not a separate binding surface. The source must be unambiguous, belong to the screen, and return a single item (an optional result is fine).

The `screenplay-ui/1` contract and ESM v65 carry optional `titleFrom: { data, property }` alongside the existing fallback `title`. `data` identifies the screen's existing query, and `property` is the path relative to the item it returns. Renderers reuse the data the screen is allowed to show; the binding does not grant access or cause a new fetch. Models without the binding retain their previous ESM version and bytes.
