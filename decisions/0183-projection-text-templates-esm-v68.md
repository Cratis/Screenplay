# 0183 — Text templates in executable projection mappings

- **Status:** Accepted
- **Date:** 2026-12-09
- **Issue:** #1227

## Context

Screenplay already parses projection string templates. The executable model refused all of them because the Chronicle projection engine could not evaluate them. Chronicle [#6665](https://github.com/Cratis/Chronicle/issues/6665) implements templates with one source event and limits their placement and value types.

## Decision

A `from` or `join` handler may `set` or `set once` a scalar text property using a template. Literal text, scalar event property paths, the event source identity, and admitted scalar context/actor paths contribute ordered parts. Parts use Chronicle's invariant formatting: null or absent optional values contribute empty text, required numeric defaults contribute zero, and booleans are lowercase. Date-times, including `$eventContext.occurred` and DateTime-based concepts, are not admitted because Chronicle can render them in host-local time. A reference evaluator can refuse context unavailable in its fact model; admitting a path to ESM does not promise it can synthesize that context.

Models with admitted projection templates select ESM v68. Canonical projection values have the `template` discriminator and a nonempty ordered `parts` array. A part has either `text` or `value`. The latter holds an existing event property, source identity, or event context projection value. The AST, printer, and v68 wire shape stay the same. Strict ESM admission requires each resolved event property path segment in a hole to be an identifier. Literal `${` is not admitted in text, including across adjacent ESM text parts, and a backslash cannot escape a projection template hole. Older models with no template keep their previous version and byte shape.

`PLAY1201` is retired. `PLAY1202` refuses targets and operations, `PLAY1203` refuses a template key reaching the binder, `PLAY1204` refuses graph mappings, `PLAY1205` refuses `every`/`all` mappings, and `PLAY1206` refuses unsupported parts. Both source compilers also report `PLAY1206` for date-time holes before binding. In both source compilers, a typed composite key part containing a template is refused with `PLAY0073` before binding; do not replace this error with `PLAY1203`. Both source parsers report `PLAY1207` for attempted literal interpolation openers or backslash escapes for holes in projections only. Capture templates keep treating a backslash before a hole as literal text followed by the interpolated value.

## Consequences

A Chronicle consumer lowers event paths to `${path}`, event source to `${$eventSourceId}`, and context/actor reads using the same expressions as ordinary projection values inside the hole. Literal-only templates may lower directly to a string literal or to Chronicle's delimited expression with an empty string hole where the runtime requires one. Do not add that synthetic hole to ESM.

Use Chronicle kernel `19.224.0` or later and run the canonical corpus against it. [Release `19.224.0`](https://github.com/Cratis/Chronicle/releases/tag/v19.224.0) contains [PR #6677](https://github.com/Cratis/Chronicle/pull/6677). Chronicle conformance then upgrades `Cratis.Screenplay`, admits the mapping-template vector, and keeps its exception for key templates. Stage's executable sandbox and corpus consumers must recognize v68 rather than dropping the mapping.
