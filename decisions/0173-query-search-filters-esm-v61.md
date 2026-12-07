# 0173 — Query search filters in ESM v61

- Status: accepted
- Related: Cratis/Screenplay#1416, [0152](0152-text-and-membership-conditions-esm-v45.md), [0069](0069-admit-equality-query-filters-as-esm-v14.md), [0108](0108-admit-query-where-predicates-with-clock-operands.md)

## Decision

A collection query can declare `filter search String optional matching title contains search or author contains search`. The filter and each compared read-model property must be scalar String or a String concept. Each comparison uses `contains` or `starts with` and compares a row property with this filter's argument. Conditions can combine comparisons with `and` and `or`.

ESM v61 adds a query filter's optional `match` condition. Its `property` is empty; each left operand refers to a row property and each right operand to the filter. A filter without a match keeps the equality contract from 0069. A match combines with `by` and any other filters using AND. Missing/null row properties do not match. An omitted optional argument or empty string does not narrow the rows. A supplied null is refused. The evaluator does not trim.

This narrows the scope of 0152's case rule: only inside `match`, operands use simple invariant lower-case mapping followed by an ordinal comparison. Existing policy text conditions remain ordinal and case-sensitive, as do equality filters. Do not add a modifier or a new operator.

A table can explicitly `search sets Query.filter` and optionally name the search box. The additive `screenplay-ui/1` list member `search` carries the query, argument, fields, and optional label. A renderer maps fields to Components' `globalFilterFields` in server mode and uses `toArguments` to send the trimmed text or omit a blank argument. Search runs before paging.

## Alternatives

Extending 0108's `where` and `argument` would introduce general predicate and parameter binding for a single, scoped search use case. A same-name equality filter cannot express a match over multiple fields, and inferring a table's search argument is unsafe when its data is not explicitly tied to one query. Reusing `matching` conditions and an explicit table binding keeps those decisions separate.
