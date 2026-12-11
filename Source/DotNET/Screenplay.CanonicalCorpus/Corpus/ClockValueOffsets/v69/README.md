# Clock value offsets, ESM v69

`source/module.play` checks a command-property offset and a protected read offset using one decision clock. A fractional read amount of 2.5 minutes allows the appointment exactly at the boundary and rejects it a second earlier. When the read's amount is shorter, the command's own minimum notice controls the boundary.

Load the source and expected canonical bytes from `ClockValueOffsetsCorpus.V69`. Compile with the supplied identity catalog, compare ESM bytes and revision, and run all four specifications after strict deserialization. Consumers that do not implement value offsets must refuse v69, not ignore or truncate the amount. See [decision 0185](../../../../../../decisions/0185-clock-value-offsets-and-condition-arithmetic.md).
