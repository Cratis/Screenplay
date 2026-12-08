# 0176: Record scaffolding is shared by the CLI and MCP

- Status: accepted
- Decision: Cratis/Screenplay#1424

`propose-records` gives MCP clients the same starting source as `cratis screenplay
scaffold records`. Matching inputs and workspace documents produce the same bytes,
including when the tool appends to a document. The proposal uses exact source and
ordinary authoring validation; it is not retained if it introduces executable
errors. Review and apply remain separate operations.

The public generator lives in `Cratis.Screenplay.Scaffolding`. MCP calls it directly;
the CLI will replace its private generator with the shared API after the library
is released. The generator emits existing constructs, so this changes neither
syntax nor the executable model wire contract.

Having MCP invoke the CLI would add a process and version dependency to authoring.
Keeping two implementations would let generated source and refusals drift. A
shared generator preserves the CLI's output without either cost.
