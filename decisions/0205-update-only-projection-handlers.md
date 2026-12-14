# 0205. Update-only projection handlers

**Status:** Accepted (L0, Q-562 option A; Cratis/Screenplay#716).

## Decision

`from PaymentRecorded key invoiceId update only` addresses one existing root read-model row by the event's payload path. The handler takes one event and an inline payload path; it has no block `key`, `parent` or composite read-model identifier. On a hit it applies ordinary `from` mappings, scope `every` mappings and normal backfill of unrelated joins. On a miss it creates nothing. The miss is discarded forever: later creation or re-creation cannot apply the earlier update, in live processing or replay.

ESM v82 adds `updateOnly: true` as the optional final member of a scoped `From` transition. Earlier versions reject the member; v82 requires at least one such handler. The default is omitted, and models that never use the form keep their previous versions and bytes.

## Alternatives rejected

- A keyed join does not preserve this behavior. It can backfill an earlier event when a row is created.
- Relaying the event through a reaction invents a second domain event merely to route a projection update.

## Render-target neutrality

Stage must refuse the form on the Cratis target until Chronicle provides an explicit no-backfill update path. It must not lower this form to a join: Chronicle `ProjectionFactory.ResolveJoin` can backfill uses by event-source id rather than the handler's payload key. A target may support v82 only where it can execute the semantics or explicitly refuse them.

Consumer admission is tracked separately for Cratis/AI (authoring skills), Stage (admit v82 with a target refusal), StudioIssues and Screenplay.CritterStack (explicitly admit or refuse v82). The Chronicle admission dependency is the no-backfill execution path, including vectors for late re-creation with both matching and different event-source ids.
