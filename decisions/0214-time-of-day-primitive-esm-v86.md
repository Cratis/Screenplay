---
id: 0214
title: Time of day is the Time primitive, admitted by ESM v86
status: accepted
stage: none
class: contract
reversibility: costly
decided: 2026-12-22
decider: woksin (Cratis/Screenplay#1596)
applies-to:
  - Documentation/screenplay/concepts.md
  - Documentation/screenplay/grammar.md
  - Source/DotNET/Screenplay/Syntax/PrimitiveNames.cs
---

# 0214. Time of day is the `Time` primitive, admitted by ESM v86

## Context

[Cratis/Screenplay#1596](https://github.com/Cratis/Screenplay/issues/1596) asks for a time of day. Screenplay has `Date` and `DateTime`, so opening hours and similar values were `String`, with no validation or ordering. Applications may already declare a concept or type named `Time`.

The recommended option was chosen under woksin's delegation of 2026-12-22: "you can decide and answer all that have clear recommendations or answers or deciisojns".

## Decision

1. `Time` is a primitive type name, not a keyword.
2. A concept, type or enum that the merged local application declares as `Time` keeps the name. A bare contract import claims no shape: a `Time` reference stays an unresolved import and never becomes the primitive. A rename that would capture existing primitive uses, or leave a concept base invalid, is refused.
3. A value is authored as `HH:mm`, `HH:mm:ss` or `HH:mm:ss.f` (one to seven fraction digits), from `00:00` to `23:59:59.9999999`. `24:00`, offsets, `Z` and leap seconds are refused. Nothing is rounded or trimmed.
4. The canonical form is `HH:mm:ss.fffffff`, so ordinal order is time order. Order does not wrap at midnight.
5. The primitive discriminator is `"time"`, and using it selects ESM v86. Other models keep their version and bytes.
6. Comparisons are admitted in command conditions, command and property `validate` rules (literal operand only), fixed query row filters and query tones.
7. Clocks, `Date` composition, time arithmetic, interval endpoints, event subjects, event source and stream ids, caller-sourced query keys and projection text templates do not admit `Time`.

## Options considered

- **A. `Time` with declarations taking precedence (chosen):** matches `Date` and `DateTime` and changes no existing model. An author who declares `Time` cannot also use the primitive.
- **B. `TimeOfDay`:** says what it means and collides less, but does not match the existing names.
- **C. Reserve `Time`:** one meaning everywhere, but it breaks applications that declare it.

## Default if unanswered

Times of day stay `String`, without validation or ordering.

## Verification

**Done when** both compilers accept and refuse the same forms and the executable model binds the admitted positions as ESM v86.

**Verify by** the `Time` cases in the conformance diagnostic vectors and the C# specifications.

## Consequences

- Consumers must admit ESM v86 or refuse it visibly. OpenAPI maps `Time` to `type: string` with a `pattern`, not `format: time`.
- The version number is provisional until release; another change can claim it first.
- Combining `Date` and `Time`, and a clock form for the time of day, need their own decisions ([0106](0106-selectable-calendar-zones.md) owns the calendar).
