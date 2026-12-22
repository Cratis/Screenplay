---
id: 0210
title: Pass host-resolved identity details to command execution
status: accepted
stage: implemented
class: contract
reversibility: costly
decided: 2026-12-18
decider: woksin (Cratis/Screenplay#1529)
amends: 0204
applies-to:
  - Source/DotNET/Screenplay/Semantics/Execution/**
  - Documentation/screenplay/identity.md
---

## Context

[0204](0204-identity-block-admission.md) requires hosts to resolve details once per request, as the caller. The reference evaluator does not execute code- or file-sourced details, and the .NET execution request had no way to carry a host's result.

## Decision

The .NET host may supply an optional `SemanticExecutionRequest.IdentityDetails` dictionary keyed by declared detail name. Only values for an authenticated caller are used. In an admitted event mapping, a supplied value takes precedence over the declared source. An explicit `SemanticValue.Null` means absent without falling back: an optional property is omitted and a required mapping is rejected. With no entry for a detail, the evaluator still resolves claims from the caller and refuses unsupported sources. Resolution remains the host's responsibility; the evaluator does not execute the source body.

This is an execution-request API only. ESM v81 admission, canonical bytes, and claim-based authorization are unchanged. A query-sourced detail remains read-model typed and cannot be mapped to an event, even when a host supplies a value for it.
