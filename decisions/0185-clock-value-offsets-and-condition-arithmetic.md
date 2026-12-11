# 0185 — Value offsets on clock operands and arithmetic on the left of require

- **Status:** Accepted
- **Date:** 2026-12-10
- **Issue:** #1228

## Context

Commands can compare dates against one fixed instant or calendar, but a literal offset cannot express notice periods and grace periods carried by the command or by a protected read.

## Decision: clock value offsets (ESM v69)

In a command condition or property comparison rule, a clock offset can take a required scalar `Int` or `Decimal` command property. In `require` only, a protected `read.property` can supply the amount. Read-dependent rules and production guards stay refused: property rules run before reads and production guards do not receive read values. Event mappings and query tones stay literal-only.

The amount is unsigned; `+` or `-` selects the direction. `now` takes fractional durations (one day is 24 hours). `today` applies whole days to the local calendar date; `date of now` applies the duration before converting to the selected calendar. Missing, null, negative, non-whole `today` or out-of-range offsets reject with a Contract failure. The runtime uses the already-resolved decision instant and protected values, not a new clock or read.

A model using the feature selects ESM v69. Value offsets write `{amountFrom: {property, read?}, sign, unit}`, with `sign` either `1` or `-1`. Literal offsets retain `{amount, unit}` and do not select v69. Readers that do not support v69 must refuse the model.

## Decision: left-side numeric arithmetic (ESM v70)

A command `require` or `produces when` comparison can add and subtract required scalar `Int` and `Decimal` values on the left. Terms are command properties or literals, with protected reads allowed only in `require`. A decimal term widens the result to Decimal. The comparison takes a numeric operator and a single right-hand numeric literal or property of the result type. Clock operands are a separate form; neither general precedence nor arithmetic on the right is introduced.

The executable operand carries an ordered `arithmetic` list of signed terms. Evaluate them left to right with Decimal arithmetic. A missing value or Decimal overflow rejects with a Contract failure. A model using this form selects v70; v69 and older documents retain their shape and cannot carry the new operand.
