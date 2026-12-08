# 0175. Compute query row status on the server (ESM v63)

**Status:** Accepted

## Decision

A declarative query can add one `tone <name>` block. The first matching case yields the status words in `<name>` and `success`, `warning` or `danger` in `<name>Tone`. `otherwise` is optional and last. If nothing matches and there is no fallback, both fields are null. These are result fields, not persisted read-model fields. OpenAPI describes both fields as nullable and not required. Status words are quoted literal text in v63; localized references have no wire meaning and are refused (PLAY1186). An agreed localization contract can widen this additively.

A table over that query must show the status words, not only a colour (PLAY1185). `screenplay-ui/1` adds the optional list `toneField`, and the authored status column has `kind: status` and a `tones` map. A table target that does not identify a unique query must not borrow another query's tone. A second block is invalid (PLAY1184) because Scene accepts only one `toneField`. A label may repeat only with the same tone (PLAY1184), because Scene chooses the status icon from a map keyed by the shown text. These renderer-driven limits can be widened additively once the renderer contract can represent the additional choices.

Conditions compare scalar row fields to literals; a null input does not match except for `== null`. This position alone also admits `Date` versus `today` or `today` offset by integral days. Other clock forms remain refused here pending #1229. The server uses the application calendar (decision 0106); snapshot reads classify once, and observable hosts re-evaluate at a local date boundary even when underlying data has not changed. The renderer reads the two computed fields and never evaluates the condition or uses its own clock.

ESM v63 adds the query's `tones: {field, cases, otherwise?}` member. Readers below v63 refuse it; models without a tone keep their previous version and bytes. The UI additions are absent when no tone is authored.

## Alternatives

A renderer-side guard would duplicate the semantic rules and depend on browser time. Persisting the tone in a projection would leave it stale when the local date changes without an event. Neither is admitted.
