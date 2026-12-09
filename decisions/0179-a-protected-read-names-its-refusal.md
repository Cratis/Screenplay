# 0179. A protected command read names its refusal (ESM v64)

**Status:** Accepted

## Decision

A command `reads` line under `command reads protected` can end with `message "<text>"` or `message $strings.<key>`. When no instance of the read model exists, the command is rejected with `Validation` and that text, or the localized text of the key. Without the clause the refusal stays `<ReadModel> does not exist.` (decision 0171); the clause replaces only the message and never adds the key or any event detail.

An empty, unquoted or non-strings message is PLAY1191. A `message` on a reaction or policy `reads`, or on a command read that does not bind as a protected read, is PLAY1192 because nothing could show it. A `$strings` key that no catalog defines follows the existing PLAY0357 rule.

ESM v64 adds the optional `message` member to a protected read (`DecisionRead`). A model without the clause keeps its previous version and bytes, the printer prints no clause for it, and a reader below v64 refuses a read that carries one. The refusal for a key the event store refuses (empty, `*`, containing `#`, padded) uses the same text, as it does today.

## Alternatives

A generated text that includes the key was rejected by decision 0171, because runtime keys can hold private data. A separate refusal construct would duplicate what a read line already says. Neither is admitted.
