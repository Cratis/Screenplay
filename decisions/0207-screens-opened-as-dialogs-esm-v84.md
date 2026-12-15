# 0207. Screens opened as dialogs (ESM v84)

Status: accepted and implemented. Issue: Cratis/Screenplay#685.

## Context

A model author needs to open a screen over the current one without copying it into a dialog template or navigating away. Woksin ruled on 30 October 2026 that the screen itself is the dialog content. The issue’s earlier note that no ESM version was needed is superseded: the lane owner confirmed that screen navigation is canonical ESM, so an executable consumer needs a versioned way to distinguish this from page navigation and dialog templates.

## Decision

`open dialog screen <Screen>` opens an existing screen over the current screen, which stays active. `with <key> from <binding>` supplies its keys at open time. A toolbar can express the same navigation with `item <name> dialog screen <Screen>` and `parameter <key> from <binding>`. `open dialog <DialogTemplate>` and `item <name> dialog <DialogTemplate>` keep their existing meanings, including for a template named `screen`.

An explicit target `fits` list must include `dialog`; an absent list permits it. Resolve the target in the normal screen scope. `PLAY1242` warns when that reference is unknown or ambiguous. `PLAY1243` refuses a fit mismatch; `PLAY1244` refuses an unknown or repeated key; `PLAY1245` reports every omitted key. If a target’s adoption provision names a composite query key part, report `PLAY0661` at the new opener. Existing adoptions are unchanged. A screen dialog has neither a success nor a failure continuation (`PLAY0320`) and returns nothing, so `on result` is refused (`PLAY1246`). A result payload needs its own future contract.

Review clarification: one open-time key must identify one query argument. When different target queries use the same key name, the native compiler reports `PLAY1244` at the opener with an ambiguity message. Repeating the same query does not make its argument ambiguous. This does not change the ESM contract.

ESM v84 records navigation with `opens: "screen-dialog"` and optional `parameters` entries containing `name`, `argument` (the target query argument ID) and `from` (the authored binding).

## Consequences

Renderers must open the screen over the current one with the supplied key values and dismiss only the innermost dialog on `close dialog`, or refuse with a typed reason. Models without screen-dialog navigation retain their previous behavior, version and canonical bytes.
