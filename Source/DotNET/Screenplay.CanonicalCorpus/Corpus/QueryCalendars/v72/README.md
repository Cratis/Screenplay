# Query calendars — ESM v72

The literal calendar makes the tone overdue at midnight in Oslo even though the scenario supplies UTC.
The other query gets its zone from a declared context member; `given time zone` fills it for the fixed filter.
A separate slice has a fixed filter with no calendar and can still be exported at ESM v71.

Regenerate with `SCREENPLAY_REGENERATE_QUERY_CALENDARS_CORPUS=1` and the `for_QueryCalendarsCorpus` specification.
