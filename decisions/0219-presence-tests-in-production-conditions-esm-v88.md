---
id: 0219
title: A production condition tests whether an optional command property was supplied in ESM v88
status: proposed
stage: none
class: contract
reversibility: costly
amends: 0087, 0107, 0108
applies-to:
  - Source/DotNET/Screenplay/**
  - Source/Screenplay/**
  - Documentation/screenplay/**
  - Samples/**
---

# 0219. A production condition tests whether an optional command property was supplied in ESM v88

## Context

A command input can be optional while the fact it describes is not: a note is either given, and worth recording, or there is no fact. A `produces when` condition could not tell the two apart, and an optional property could not fill a required event property, so the model had no portable way to record a fact only when its input was supplied ([Cratis/Screenplay#1622](https://github.com/Cratis/Screenplay/issues/1622)).

Three accepted records keep optional operands in command conditions refused: [0087](0087-admit-chronological-date-and-datetime-ordering-in-command-conditions.md) item 5, [0107](0107-admit-today-and-now-in-command-conditions.md) item 3 and [0108](0108-admit-query-where-predicates-with-clock-operands.md) item 4. All three decide comparisons of values. None considers a test of whether a value is there.

## Decision

1. A command's `produces when` may compare an optional command property with `null`: `P != null` (supplied) and `P == null` (omitted). The property is a direct property of the command, on the left, of any type, including a collection or a composite. The test never looks at the value: `""` and an empty list are supplied.
2. For command input, an omitted property and one given as `null` both count as absent.
3. `P != null` proves `P` present. `A and B` proves what either side proves. `A or B` proves nothing, and neither does `P == null`.
4. A proven property may fill a required event property through a direct mapping `target = P` in that production. Only the outer optionality is dropped; the type and concept rules of the mapping still apply. `for`, tags, the response and other productions see the property as optional.
5. This narrows 0087 item 5, 0107 item 3 and 0108 item 4 for this one form only: `P == null` and `P != null` in a command's `produces when`. Every other optional operand stays refused, including in `require`, and `note != null and note == "x"` is still refused. 0108's rules for query rows do not change.
6. `null` is refused with ordering and text operators, against a required property, on the left, against a nested or read path, and in every other position: `require`, `where`, policy conditions, lifecycle guards, captures and reaction productions. Query tones and row filters keep the `null` comparisons they already admit.
7. The model keeps the existing comparison shape: the property operand, `==` or `!=`, and a `null` value operand. No marker records the narrowed mapping; consumers derive it from the production's condition.
8. Only a model with a presence test in a command production selects ESM v88. Earlier models keep their version, bytes and revision.

## Options considered

- **A `supplied` operator or keyword.** `== null` and `!= null` already parse in every condition; a second spelling would add syntax without adding meaning.
- **Treat `""` or an empty list as absent.** It would change the meaning of a value by its type and disagree with what `optional` means elsewhere.
- **Narrow across `or`.** Sound only when both sides prove the same property, which an author can write as one test. Refusing keeps the rule readable.
- **A marker on the narrowed mapping.** It could contradict the condition, and the condition already states it.
- **Keep v87 because the shape is unchanged.** A v87 consumer would accept a condition and an optional-to-required mapping it does not understand.
- **Admit `require P != null`.** A command that needs the value declares the property required.

## Default if unanswered

The form stays refused. An author records the optional fact through a separate command or a required property.

## Consequences

- Consumers must admit v88, decide a presence test before any comparison by type, and copy a proven value into the required property, or refuse the model.
- A production condition selects whether one fact is recorded. There is no `else`; the omitted case needs its own `produces when P == null` if it records something.

## Verification

Done when: a command with an optional `note` records an event requiring `note` when it is supplied and not when it is omitted, the model selects ESM v88, and earlier goldens and schemas are byte-identical.

Verify by: the binding, execution and versioning specifications of the semantic model, and the `ChangeInvoiceStatus` specifications in the Invoicing sample.
