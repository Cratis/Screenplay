---
id: 0217
title: A compute body with several outlets returns through one generated factory per outlet
status: proposed
stage: none
class: contract
reversibility: costly
amends: 0159
applies-to:
  - Documentation/screenplay/workflows.md
---

# 0217. A compute body with several outlets returns through one generated factory per outlet

## Context

A workflow `compute` node has either one `next` outlet or two or more outlets that the author names ([0159](0159-systems-with-abilities-extensions-and-durable-invocations.md), section 6). The body chooses the outlet. 0159 shows the C# only for a single `next`: `return new { score = ... };`. With several outlets nothing says how the body names its choice.

`SemanticComputeBodyResult.Computed(outlet, returned)` is what a provider answers to the evaluator. It is not what an author writes. Without a stated form, every host invents one, and the same `.play` source works in one host and fails in another ([Cratis/Screenplay#1606](https://github.com/Cratis/Screenplay/issues/1606)).

The typed-context descriptor already carries the outlet names and the `returns` names, types and optionality. It references model types; the host binds those to the C# types it generates, as it does for `context`. Outlet names are distinct by ordinal comparison and may be written in quotes, so `high` and `High` can both exist, and so can `"needs review"`.

## Decision

1. **One `next` outlet.** The body returns an object with exactly the declared `returns` names: `return new { score = 80 };`. There is no `result` parameter.
2. **Several outlets.** The host generates a parameter named `result`, beside `context`. It has one method per declared outlet, and the body returns what the method answers: `return result.High(score: 80);`. Returning an object instead is refused.
3. **Each method takes every `returns` field.** Parameters follow the declaration order and have the types the typed context gives them. An optional field has a nullable parameter; the body passes `null` rather than leaving it out. Arguments may be named or positional.
4. **Names are the declared names, unchanged.** Outlet `high` gives `result.high(...)`, outlet `High` gives `result.High(...)`, and field `score` gives the parameter `score`. A name that is a C# keyword takes the `@` prefix.
5. **A name C# cannot keep apart is refused.** Before compiling a body with several outlets, the host refuses the node when an outlet or a `returns` name is not a C# identifier, such as `"needs review"`, is not in Unicode normalization form C, or when C# treats two outlets or two `returns` names as the same identifier (it ignores formatting characters). The refusal states the names. The host never invents a spelling.
6. **The body's return type is the generated answer type.** Only the outlet methods create it, so `return result.ToString();` does not compile. Calling a method chooses nothing until its answer is returned. Returning null is a fault, and the result is Unsupported.
7. **The generated types' names are not part of the contract.** They must not clash with a declared outlet or a type in the model. A body reaches them only through `result`.

The provider still answers `Computed(outlet, returned)` with the declared outlet name. The context and result versions stay at 1, and the descriptor, its contract revision and the executable semantic model do not change.

## Options considered

- **A. `result` with one method per outlet (chosen).** An undeclared outlet or a missing field does not compile. `result` is already the name of the generated parameter of a command handler with `may produce` ([0119](0119-admit-command-handlers-that-declare-possible-events.md)).
- **B. A static `Outlets` type.** The same safety, but its name can clash with a type in the model or an outlet called `Outlets`, and it is a second convention next to `result`.
- **C. An object with an `outlet` member, `new { outlet = "High", score = 80 }`.** Rejected: a misspelled outlet compiles and fails at run time, and a `returns` field may itself be called `outlet`.
- **D. PascalCase method names.** This would match the members of `context`. Rejected: `high` and `High` would give the same method, and hosts would have to agree on how to split `needs_review`. An author who wants C# casing names the outlet `High`, as ability outcomes are named.
- **E. A `result` parameter for a single `next` too.** Rejected: two forms for the same node, and the object form is already published.

## Default if unanswered

Hosts refuse compute nodes with several outlets, as Stage does today.

## Verification

**Done when** `workflows.md` states both forms with an example of each.

**Verify by** the documentation specifications, and by a host that renders `result` from the typed context and its own bindings for the model's types, including a `returns` field whose type is an enumeration, and that refuses the names in item 5, including a decomposed `Café` (Cratis/Stage#1325).

## Consequences

- A host can compile compute bodies with several outlets from the published sidecar and the C# types it already generates for the model. Screenplay stays free of C# tooling ([0012](0012-typed-context-descriptor-and-command-handler-role.md)).
- A body whose node gains a second outlet must be rewritten from the object form to `result`.
- Renaming an outlet breaks the body at compile time in the host, not in Screenplay.
