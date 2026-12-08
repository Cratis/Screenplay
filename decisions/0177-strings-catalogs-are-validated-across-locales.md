# 0177: Strings catalogs are validated across locales

- Status: accepted
- Decision: Cratis/Screenplay#1412

A .NET host calls `StringsCatalogValidator.Validate` with paths and catalog contents. This supports unsaved translations without requiring disk access. It returns the shared `Diagnostic` shape, with structured arguments alongside the catalog path and location, rather than introducing another result type.

A catalog family shares an ordinal directory and base name; `/` and `\` are equivalent directory separators. Catalogs without a locale are validated on their own. A key missing from any locale in the family is a warning (`PLAY1187`), since the application may fall back to another locale. Placeholder differences (`PLAY1188`), invalid message syntax (`PLAY1189`), and malformed lines (`PLAY1190`) are errors. Duplicate keys do not get a diagnostic; the first occurrence is used for comparisons.

Placeholder names are compared with those of the `en` catalog, matched case-insensitively, if it has a valid value for the key. Otherwise the first ordinal locale with a valid value is the reference. A single reference avoids the noise of pairwise comparisons and does not assume that the largest placeholder set is correct.

`StringsFile` keeps translator comments in order, retaining one blank line between groups in files with comments. Files without comments still write the existing compact, aligned output. An ordered line model keeps the note beside the right assignment without changing the existing `StringsEntry` constructor; a separate comments list would lose that placement. `FromLines` builds such a catalog without making the current `StringsFile` constructor ambiguous.

These are C# host-level checks on companion files, not `.play` diagnostics. The TypeScript code table lists the codes for parity; the TypeScript compiler, editors, MCP server, and CLI do not run these checks. This changes neither `.play` syntax nor the executable model wire contract.
