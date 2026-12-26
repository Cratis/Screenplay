# Computed query day differences — ESM v91

An observable query filters, tones and counts overdue days using the same date in Oslo at midnight, despite the UTC fixture zone. A stored-date calculation returns null when a date is missing and does not need a clock. A keyed optional query returns a negative count for a future due date and no result for a missing key.

Regenerate with `SCREENPLAY_REGENERATE_QUERY_COMPUTED_FIELDS_CORPUS=1` and the `for_QueryComputedFieldsCorpus` specification.
