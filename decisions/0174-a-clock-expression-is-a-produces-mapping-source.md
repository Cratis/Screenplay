# 0174: A clock expression is a produces mapping source

- Status: accepted
- Decision: Cratis/Screenplay#1419
- Builds on: [0106](0106-the-application-calendar-and-clock-operands.md), [0107](0107-admit-today-and-now-in-command-conditions.md)

A command can map `dueDate = today + 14 days` into a produced event without declaring a command input. `today` and `date of now` (with optional offsets) require scalar Date targets; `now` requires scalar DateTime. Existing command properties win over bare clock names. This position does not admit clock occurrences in reactions, projections, routes or handler event declarations, nor `date of` a command property.

Use the command's occurrence instant and calendar; never sample host time separately. The same instant supplies `$context.occurred`, and the event retains the computed value as a fact. Specify the occurrence with `given clock` in a scenario. Missing clock input and an out-of-range result are contract failures; `today` retains the whole-day offset rule.
For a reaction-invoked command, use the triggering event's `Occurred` instant; `now ± N days` adds or subtracts `N × 24` elapsed hours, `today ± N days` adds or subtracts `N` calendar days in the resolved calendar, and optional `Date?` and `DateTime?` targets are accepted.

ESM 62.0 adds the produced mapping source `{kind: 'clock', clock: ClockOperand, type: TypeReference}`. `ClockOperand` has the existing v37 shape. Earlier readers refuse this variant. Models without clock mappings retain their previous versions and canonical bytes. The compiler reports `PLAY1181` for scalar type mismatches.
