# 0181 — A screen supplies fixed query filters

- **Status:** Accepted
- **Date:** 2026-12-10
- **Issue:** #1203

## Context

A screen such as an overdue invoice list needs the same query as the full list but always supplies one argument. A second query would duplicate the existing query declaration; inline `where` would give screens their own query semantics.

## Decision

A `data … via query` block can contain `filter <argument> = <literal>` lines. Each names one of the query's caller-supplied filters and passes a non-null scalar of its type. A `by` key or a filter declared with `from` is not caller-supplied (PLAY1196). A wrong type or non-literal is rejected (PLAY1197). A second assignment, including `search sets` for the same query argument on the same screen, is rejected (PLAY1198).

Only models using fixed screen arguments select ESM v66. Canonical screen data stores `{filter, value}` entries in query declaration order, with semantic filter identities. `screenplay-ui/1` presents `{argument, value}` entries in ordinal argument-name order. Both omit the member when no filters are set. Consumers combine the fixed arguments with the query's other inputs; a control does not override them. This is not a new predicate or filter control.

## Consequences

The Invoicing example narrows its list to overdue invoices without changing the tenant filter supplied by its query context. That context-sourced filter still refuses executable admission (PLAY0268); an executable Projects fixture pins the v66 round trip and the UI contract shared by both readers. Stage and Scene must pass fixed arguments rather than drop them and fetch a broader result.
