# 0186: Fixed query row filters

- **Status:** Accepted
- **Date:** 2026-12-10
- **Issue:** #1229

## Decision

An unkeyed declarative collection query, snapshot or observable, may declare `filter dueOn < today` alongside caller parameters such as `filter status String optional`. Fixed filters add no arguments. Multiple lines conjoin into the optional `where` condition of an ESM v71 query. The condition uses existing comparison, logical and clock operand shapes. Readers must reject `where` when the declared version is below v71.

`today` compares with a Date in the application's calendar, `now` with a DateTime instant. The latter admits fixed days (24 hours), hours and minutes; the former admits only fixed whole days. DateTime against `today` is refused with guidance to use `now - N days`. Single `=`, keyed and performer queries, collection-valued fields, `date of`, value offsets and arithmetic are outside the admitted form. `now` is not added to tone cases.

Authorize and validate arguments first, intersect caller filters and policy narrowing with the fixed predicate, then decorate the remaining rows with tones. Use the same captured instant and calendar for both predicates and tones. The reference runner takes its instant and optional zone from specification givens. Hosts own observable invalidation; per-tenant or per-user zones and reevaluating projections at clock boundaries remain separate decisions.
