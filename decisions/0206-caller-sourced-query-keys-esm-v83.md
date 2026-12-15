# 0206. Caller-sourced query keys (ESM v83)

Status: accepted and implemented. Issue: Cratis/Screenplay#1512.

## Context

A read that always returns the caller's data should not take their identity as a request parameter. A policy can bind a request key to the caller, but it cannot eliminate that parameter. Graph query specifications could previously assert authorization only when run from source.

## Decision

Admit `by <part> <Type> from $identity.id` or `$identity.userName` on declarative read-model queries, including parts of a composite single-instance lookup. `$context.identity` is an equivalent spelling. Admit `String` and text concepts, not UUIDs or enumerations. Unsupported sources and graph query parts with a source report `PLAY1240`; unsuitable types report `PLAY1241`. Filters and explicit scoping are unchanged, and opaque queries still refuse context-sourced parameters.

Before authorizing or looking up rows, replace sourced key parts with the corresponding authenticated caller value. Neither screen bindings nor request values can set them. An unauthenticated caller or missing value yields `Unauthorized`. Policies compare against the filled key. Specifications name only request-supplied parts and can set a distinct `userName` in `given caller`.

ESM v83 adds optional `source` to `QueryArgument` and `QueryKeyPart` (`identity.id` or `identity.userName`), optional `userName` to `Caller`, and optional `givenCaller` and true-only `thenDenied` to `GraphSpecification`. Graph queries continue to use request parameters; the new graph members carry the authorization fixture and expectation, not a new query shape.

## Consequences

Hosts must fill caller-owned parts from verified identity (subject and user name), omit them from endpoint and proxy parameters, and refuse missing identity before reading. Targets that cannot enforce this must reject these models. Models without these v83 features retain their previous version and canonical bytes.

The Library sample’s `MyLoans` remains on the unadmitted filter-and-scope form: it uses `filter … from` with a Uuid `MemberId`. A caller-owned Uuid query key needs a separate decision.
