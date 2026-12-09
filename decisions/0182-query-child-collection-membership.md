# 0182 — Query filters can test child-collection membership

- Status: accepted
- Related: Cratis/Screenplay#1202, [0152](0152-text-and-membership-conditions-esm-v45.md), [0173](0173-query-search-filters-esm-v61.md)

## Decision

A bare query `filter` remains same-name read-model property equality. It must not be inferred as an existential test or silently ignored. When such a filter has no same-named property but has an eligible collection, PLAY1199 suggests explicit membership. A declarative read-model collection query can use `matching tags contains label` for a collection of scalars, or `matching labels.label contains label` for a direct scalar member. No deeper path or optional collection is admitted; unsupported forms report PLAY1200.

`contains` tests exact semantic equality for collection elements or the selected member, not the case-insensitive text search of decision 0173. An omitted optional argument or supplied empty text does not constrain rows. Null and missing member values do not match. Membership applies before paging and composes with the other query constraints. Membership-only filters are not table search inputs (PLAY1178).

These queries select schema 67 with language/semantic version 67.0. The left condition operand still stores `property` as the root collection's semantic ID, with one optional `member` semantic ID on the element type. A scalar collection has no `member`; its type distinguishes membership from text search. Consumers must either implement the query or reject v67; they must not omit the predicate. Models not using membership retain their previous versions, canonical bytes and revisions.
