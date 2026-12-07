// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp;

static class McpToolCatalog
{
    internal static readonly string[] IdentityProperties = ["semanticRenames", "eventRenames", "retiredSemanticAddresses", "retiredEventAddresses"];
    const string ReviewProposal = " Review with read-proposal before apply; this tool does not write files.";
    static readonly McpToolDefinition[] _tools = WithReleaseBaselinePins(
    [
        new("run-specifications", "Run all specifications or select by exact specification address, semantic ID or scope. A table address selects all cases; a derived address selects one. Runs the current model or the retained proposalId snapshot in the reference evaluator, without writing. Reports passes, failures and unsupported execution; unbound models return executable diagnostics. Pin expectedSourceRevision on continuation.", [], ["proposalId", "specification", "scope", "offset", "limit", "expectedSourceRevision"]),
        new("repair-capabilities", "Read the v1 saved-file repair contract: supported diagnostics, required inputs, formatting consent, limits and evidence rules. Use read-workspace view=repairs to discover actual candidates. No root or writes required.", [], []),
        new("describe-application", "Return compact model counts, commandReadMode and protected-read readiness, or paged logical children/declarations under a parent address. Split headers are one logical declaration. ESM v23 admits pending intents and resolved file/inline command handlers with unconditional produces; attached bodies remain Unsupported (ImplementationBody) in reference execution and target admission is separate. This does not execute specifications.", [], ["view", "parent", "kind", "scope", "document", "descendants", "offset", "limit", "expectedSourceRevision"]),
        new("find-declaration", "Page exact-name logical declaration matches with all contributing locations. Compact by default; includeContent explicitly requests typed syntax.", ["name"], ["name", "kind", "scope", "document", "descendants", "includeContent", "offset", "limit", "expectedSourceRevision"]),
        new("search-declarations", "Search declaration names/addresses by exact, prefix, or contains match, scoped to a hierarchy/document/kind. Returns compact revision-bound pages, not whole ASTs.", [], ["name", "match", "kind", "scope", "document", "descendants", "offset", "limit", "expectedSourceRevision"]),
        new("declaration-details", "Inspect one logical declaration by kind and address. Use view for summary (including concept generation and readiness), properties, occurrences, specifications/cases, persona caller, productions, streams, dependencies or syntax. Reports ambiguous or incomplete owners rather than guessing. Pin expectedSourceRevision on continuation.", ["address", "kind"], ["address", "kind", "view", "offset", "limit", "expectedSourceRevision"]),
        new("dependencies", "Page direct incoming/outgoing indexed dependencies for a kind and address; Property addresses append the member name to its owner's address. Optional descendants aggregates direct evidence across a container. Inspect roles, candidates and incomplete links; opaque evidence is not a resolved dependency or transitive runtime impact.", ["address", "kind"], ["address", "kind", "direction", "descendants", "document", "offset", "limit", "expectedSourceRevision"]),
        new("dependency-graph", "Page inferred slice/container/context edges, ordering cycles, story-order suggestions, unresolved references or independently checked dependency declarations. Evidence uses source locations; ambiguity retains alternatives. Presentation only, never edits source. Pin sourceRevision on continuation.", [], ["view", "from", "to", "scope", "direction", "kinds", "includeTestOnly", "evidenceLimit", "offset", "limit", "expectedSourceRevision"]),
        new("find-references", "Find references, owners and roles for one kind and address. For Property, append the member name to its owner's address; events select the current generation. Use before refactoring. Check compilation status, ambiguity and incomplete links; opaque or unclassified evidence is not a resolved reference.", ["address", "kind"], ["address", "kind", "offset", "limit", "expectedSourceRevision"]),
        new("find-fixtures", "Page specification assignments, including event routes and whenRedeliveredEvent locators, with authored/example/override/persona/case origins and table, case and caseParameter provenance (persona and policy provenance for synthesized callers), by specification address, role, property, or invariant textual value. Results include declared field types where known, not guesses from field names. Echo sourceRevision as expectedSourceRevision for subsequent pages.", [], ["specification", "case", "role", "property", "value", "scope", "document", "offset", "limit", "expectedSourceRevision"]),
        new("find-assertion-gaps", "Page slices with no specification declaring a then assertion (including then denied). Authored assertion presence is not runtime coverage. Echo sourceRevision as expectedSourceRevision for subsequent pages.", [], ["scope", "document", "offset", "limit", "expectedSourceRevision"]),
        new("find-specification-obligations", "Page per-declaration authored specification obligations with stable SPEC rule IDs, met/unmet status and bounded matching specification owners. Scope selects one module, feature or slice. Presence is not execution or full coverage; syntax-only constructs carry info reasons. Pin sourceRevision on continuation.", [], ["scope", "document", "offset", "limit", "expectedSourceRevision"]),
        new("processing-record", "Page the controller's declared Art. 30 processing inventory, one row per purpose, with reachable concept categories, declared protection mappings, DPIA prompts and erasure-exception/crypto-shredding conflicts. Requires error-free source, not successful executable binding. Generated from declarations in this model. Not legal advice. Controller name/contact are optional inputs, never inferred. Pin sourceRevision on continuation.", [], ["controllerName", "controllerContact", "offset", "limit", "expectedSourceRevision"]),
        new("find-modeling-smells", "Page advisory modeling questions with stable SMELL rule IDs and resolvable declaration owners. Generic names, duplicate event shapes, event fan-in/out and unread event properties (SMELL001-SMELL006) are review prompts, never compile diagnostics. Per-declaration suppression is not implemented. Pin sourceRevision on continuation.", [], ["scope", "document", "eventFanOutThreshold", "propertyFanInThreshold", "offset", "limit", "expectedSourceRevision"]),
        new("trace-lineage", "Trace one value through mappings as a paged tree. Append a property name to its command, event, read-model, screen or form address. Choose direction upstream, downstream or both (default). Check complete and breaks for missing, ambiguous, incomplete, opaque or truncated links. Advisory only; pin expectedSourceRevision on continuation.", ["address"], ["address", "direction", "offset", "limit", "expectedSourceRevision"]),
        new("merged-document", "Read merged syntax explicitly, or view=source for bounded canonical UTF-8 byte pages. Full output exceeding the response budget rejects rather than truncating.", [], ["view", "offset", "limit", "expectedSourceRevision"]),
        new("read-document", "Read exact original source bytes in base64 chunks, preserving comments, BOM and line endings. Echo sourceRevision on continuation.", ["path"], ["path", "offset", "limit", "expectedSourceRevision"]),
        new("diagnostics", "Page syntax/consistency diagnostics and opt-in completeness warnings and information, including persona coverage and ambiguity, selected by checks (comma-separated names, codes, or all). Completeness requires error-free source. Structure only; a finding is a prompt to look. Scope includes direct dependent declarations; executable readiness remains separate.", [], ["checks", "scope", "document", "offset", "limit", "expectedSourceRevision"]),
        new(McpMigration.ToolName, "Migrate the root's documents, or one document, from an older Screenplay version (from, required: an old document does not say its version) to to (default: the compiler's version), running every step between them as a typed rewrite of the syntax tree. Read-only: returns each document's changes, what needs review, the target compiler's errors and warnings and, for one document, its migrated source to apply; nothing is written.", ["from"], ["from", "to", "document"]),
        new("list-storylines", "List every storyline (or the one named) with its steps in order: a storyline names an ordered path through the model, such as a user journey. Each step reports its kind (module, feature, slice, command, event, readmodel, query, screen or reaction), its reference and note, and status resolved (with the element's kind, address and location, which declaration-details takes), ambiguous (with candidates) or missing. Storylines are authoring metadata, never executable; edit them with propose-ast (StorylineSyntax, StorylineStepSyntax) or propose-source.", [], ["name"]),
        new("ui-profiles", "Inspect application shell configuration: root and default screen templates, shell options, appearance, design system, resolved themes and modes, and diagnostics. Pass name to select one profile. Edit the underlying nodes with read-ast and propose-ast. Design systems are UI configuration, not executable model content.", [], ["name"]),
        new("recommend-layout", "Recommend single or import-based module/feature/slice layout from source size and hierarchy; slice means one file per slice. This is advice, not an edit or a compilation rule.", [], []),
        new("syntax-schema", "Discover AST kinds and typed members for propose-ast. Omit kind to page the concrete kind names with offset/limit. Pass an exact kind for its summary, members and required fields; fetch each referenced child kind separately. Describes syntax, not executable admission (PLAY0268). Matching query filters use QueryParameterSyntax.matching and require ESM v61; table search uses ScreenTableSearchSyntax.", [], ["kind", "offset", "limit"]),
        new("open-workspace", "Open a revision-bound workspace from disk or restore a portable workspaceJson export. For a new model, pass applicationName and start the source with command reads protected. The authoring verdict is separate from executable readiness. An explicit path selects a dynamic server root (required when the host has multiple roots). Returns revision and catalogRevision for proposals; includeContent opts in to document bytes. Reopen after external edits. Does not write source.", [], ["applicationName", "path", "workspaceJson", "includeContent"]),
        new("list-release-baseline", "Page admitted event revisions and their current unchanged, changed (first differing stored path), or missing status. Reports absent, valid or unreadable release baseline status without repairing it. Pin expectedReleaseBaselineRevision on continuation. Read-only; release admission is a deliberate CLI/library operation, never an MCP write.", [], ["offset", "limit", "expectedReleaseBaselineRevision"]),
        new("list-model-notes", "Page committed model notes by anchor (semanticId or address+kind), scope, kind, state (open by default) or ref. The findings view reports open questions per owning slice/container. Orphaned or ambiguous anchors are reported, not reassigned. Echo notesRevision as expectedNotesRevision on continuation. URLs are never fetched.", [], ["anchor", "scope", "kind", "state", "ref", "view", "offset", "limit", "expectedNotesRevision"]),
        new("propose-model-notes", "Propose an atomic add/edit/resolve/reopen/reanchor/remove batch in the notes sidecar, not the source. Supply workspace, catalog and notes revisions and operations. Ambiguous or incomplete targets refuse; fallback to an owning slice is reported. Review using the notes view of read-proposal before apply; no files are written here.", ["expectedRevision", "expectedCatalogRevision", "expectedNotesRevision", "operations"], ["expectedRevision", "expectedCatalogRevision", "expectedNotesRevision", "operations"]),
        new("workspace-state", "Inspect durable model identity state, containerIdentities problems (ambiguous/idCollision containers, unparsed/unplaced documents; incomplete source blocks all new assignments), independent notesRevision/notes and releaseBaseline status, revision, entries and violations, and interrupted-write status, or page exact persisted/proposal identity bytes. Pure; never repairs state implicitly.", [], ["view", "proposalId", "expectedStateRevision", "offset", "limit"]),
        new("recover-workspace", "Explicitly roll back one interrupted operation identified by workspace-state. Refuses unexpected external edits and retains uncertain recovery artifacts.", ["operationId"], ["operationId"]),
        new("propose-rename", "Rename one logical declaration by target, expectedName and newName. Rewrites proven typed references and preserves assigned identities; ambiguity and unsafe edits refuse. Event renames preserve the persisted name unless eventNeverPersisted is explicit." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision", "target", "expectedName", "newName"], ["expectedRevision", "expectedCatalogRevision", "target", "expectedName", "newName", "eventNeverPersisted", "formatting", "validation", "includeContent"]),
        new("read-workspace", "Page an open workspace view: documents, identities, diagnostics, repairs, operation/handler/rule intents, event sources and routes, or executable-model, api-description, ui-contract or capability-manifest exports. Pass expectedRevision and pin the returned view revision on continuation. Detail views may require authoringKey, requirementId or subject. For PLAY0470, use repair-intents to collect all occurrences; discovery never chooses routing intent. Read-only.", ["expectedRevision"], ["expectedRevision", "view", "scope", "offset", "limit", "requirementId", "subject", "authoringKey", "expectedCatalogRevision", "expectedModelRevision", "expectedAttachmentManifestRevision", "expectedDescriptorContractRevision", "expectedRepairEvidenceRevision", "screens"]),
        new("read-ast", "Page original AST occurrences with revision-bound handles, owners, source locations and existing semantic IDs. Filter by documentId/path/kind/name/semanticId; includeContent returns typed nodes usable as replacements.", ["expectedRevision"], ["expectedRevision", "documentId", "path", "kind", "name", "semanticId", "view", "includeContent", "offset", "limit"]),
        new("propose", "Propose an executable-only batch of whole-document operations and explicit identity migrations. Legacy single-operation arguments remain accepted." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision"], ["expectedRevision", "expectedCatalogRevision", "operations", "operation", "semanticId", "expectedDescription", "description", "documentId", "path", "stableKey", "bytesBase64", "includeContent", .. IdentityProperties]),
        new("propose-move", "Move a logical slice, feature or supported declaration by target and newParent. Migrates assigned identities and proven references; carries a declaration's standalone specifications. Refuses unsafe placement, shared specifications or changed behavior. Files stay put." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision", "target", "newParent"], ["expectedRevision", "expectedCatalogRevision", "target", "newParent", "targetHandle", "newParentHandle", "formatting", "validation", "includeContent"]),
        new("propose-property", "Add, rename or remove explicitly selected command, current event or read-model properties along proven mappings. Supply action and target, or owner/name/type for add; explicit hops and fixture values may be needed. Event evolution may require newGeneration or eventNeverPersisted; frozen events require newGeneration. Check the generations report; drafts do not migrate stored events." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision", "action"], ["expectedRevision", "expectedCatalogRevision", "action", "target", "expectedName", "newName", "alsoRename", "alsoRemove", "owner", "expectedOwnerName", "name", "type", "optional", "hops", "fixtureValue", "newGeneration", "eventNeverPersisted", "formatting", "validation", "includeContent"]),
        new("propose-number-enum-members", "Number every member by current position (0..n-1) on a wholly unnumbered enum; refuses numbered or mixed enums. A refactoring, not a diagnostic repair. Pass the enum subject and canonical formatting consent." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision", "subject", "formatting"], ["expectedRevision", "expectedCatalogRevision", "subject", "formatting", "validation", "includeContent"]),
        new("propose-extract-inline-event", "Move an inline event declaration into its slice without changing executable bytes or identities. Pass the event subject and canonical formatting consent." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision", "subject", "formatting"], ["expectedRevision", "expectedCatalogRevision", "subject", "formatting", "validation", "includeContent"]),
        new("propose-inline-event", "Move a standalone event into its single producing production only when executable bytes, identities and references are unchanged. Pass the event subject and canonical formatting consent." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision", "subject", "formatting"], ["expectedRevision", "expectedCatalogRevision", "subject", "formatting", "validation", "includeContent"]),
        new("propose-repair", "Preview one compiler repair using the diagnosticCode, subject and formatting discovered by read-workspace view=repairs. PLAY0470 requires complete destinationIntent from repair-intents and canonical formatting; never guesses a route. See repair-capabilities for inputs, limits and supported evidence pins." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision", "diagnosticCode", "subject", "formatting"], ["expectedRevision", "expectedCatalogRevision", "diagnosticCode", "subject", "formatting", "line", "includeContent", "pinRepairEvidence", "expectedRepairEvidenceRevision", "destinationIntent"]),
        new("propose-ast", "Propose atomic typed AST or document edits. Get revision-bound handles from read-ast and member shapes from syntax-schema; operations can add, replace, remove or move nodes. Typed document replacement can repair parser-invalid source without handles. Supply revision pins, formatting consent and identity continuity. Defaults to Authoring validation; Executable additionally requires binding." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision", "formatting"], ["expectedRevision", "expectedCatalogRevision", "formatting", "validation", "referencePolicy", "operations", "documents", "includeContent", .. IdentityProperties]),
        new("propose-source", "Propose whole .play documents as source text, parsed in final import placement. Supply documents, revision pins, formatting consent and identity continuity. PreserveExactSource keeps supplied text; CanonicalizeTouchedDocuments reprints it. Defaults to Authoring validation; Executable additionally requires binding. Parse failures return located diagnostics, not a proposal." + ReviewProposal, ["expectedRevision", "expectedCatalogRevision", "formatting", "documents"], ["expectedRevision", "expectedCatalogRevision", "formatting", "validation", "referencePolicy", "documents", "includeContent", .. IdentityProperties]),
        new("expand-layout", "Propose canonical single or import-based module/feature/slice layout (default slice: one file per slice, without module/feature restatements). Preserve authored container-member positions through imports and keep header comments on physical declarations. Choose Authoring validation and explicit formatting consent for full-language models; the default preserves executable-only acceptance.", ["expectedRevision", "expectedCatalogRevision"], ["expectedRevision", "expectedCatalogRevision", "layout", "validation", "formatting", "referencePolicy", "includeContent", .. IdentityProperties]),
        new("read-proposal", "Review a retained proposalId before apply. Choose a view for changes, exact before/after bytes by documentId, diagnostics, dropped comments, semantic diff, release baseline, agent exposure, notes, or PLAY0470 production destinations. Pin the returned view revision on continuation. Semantic diff reports indexed change evidence, not runtime equivalence or transitive impact. No MCP Apps required.", ["proposalId"], ["proposalId", "view", "documentId", "offset", "limit", "expectedSourceRevision", "expectedDescriptorContractRevision", "expectedRepairEvidenceRevision", "expectedNotesRevision"]),
        new("export-workspace", "Export a portable canonical workspace snapshot in bounded base64 chunks. Root-local applied identities already survive restarts without export. A proposalId selects its candidate before apply; expectedRevision must identify that snapshot.", ["expectedRevision"], ["expectedRevision", "proposalId", "offset", "limit"]),
        new("discard-proposal", "Discard one connection-local proposal without writing source files.", ["proposalId"], ["proposalId"]),
        new(McpVisualization.ToolName, "Draw the application as an event model board in the host's view. Without arguments it shows the model on disk. proposalId shows what that outstanding proposal would change; sketch draws a what-if from whole .play documents laid over the disk model, which is never validated as a proposal nor written. Returns a short change summary; the board itself is for the person.", [], ["proposalId", "sketch"]),
        new("semantic-diff", "Compare before and after sources for the same application without changing the workspace. Each side selects the active workspace, a model folder/worktree path (not a Git ref), or a complete workspaceJson export. Reports identity, semantic and slice changes with direct indexed dependants, not runtime equivalence. includeAgentExposure compares explicit allowlists, not effective authorization. Pin the pair's expectedSourceRevision on continuation.", [], ["before", "after", "beforeWorkspaceJson", "afterWorkspaceJson", "offset", "limit", "expectedSourceRevision", "includeAgentExposure"]),
        new("apply", "Apply only an accepted server-produced proposal after revision and exact disk checks. Rechecks frozen resolved event contracts and refuses StaleReleaseBaseline if the proposal's baseline changed; optional expectedReleaseBaselineRevision pins it. Source authoring acceptance does not imply executable readiness. Notes proposals verify their pinned notes revision and journal the sidecar without source changes. Failures return rollback/recovery status; this is not crash-atomic multi-file visibility.", ["proposalId", "expectedRevision", "expectedCatalogRevision"], ["proposalId", "expectedRevision", "expectedCatalogRevision", "includeContent", "expectedRepairEvidenceRevision"])
    ]);

    internal static IEnumerable<object> Describe(bool visual = false) => _tools.Where(tool => visual || tool.Name != McpVisualization.ToolName).Select(tool => tool.Name == McpVisualization.ToolName
        ? new
        {
            tool.Name,
            tool.Description,
            inputSchema = McpToolSchemas.For(tool),
            annotations = Annotations(tool),
            _meta = new { ui = new { resourceUri = McpAppResources.BoardUri } }
        }
        : (object)new
        {
            tool.Name,
            tool.Description,
            inputSchema = McpToolSchemas.For(tool),
            annotations = Annotations(tool)
        });

    internal static void Validate(string name, JsonElement arguments, bool visual = false)
    {
        var tool = _tools.SingleOrDefault(tool => tool.Name == name && (visual || name != McpVisualization.ToolName)) ?? throw new McpFailure($"Unknown tool '{name}'.", -32602);
        RequireFormattingConsent(name, arguments);
        McpJson.ValidateObject(arguments, tool.Properties, tool.Required);
        foreach (var property in arguments.EnumerateObject())
        {
            ValidateArgument(name, property);
        }
    }

    static void RequireFormattingConsent(string name, JsonElement arguments)
    {
        if (name == "propose-repair" && arguments.ValueKind == JsonValueKind.Object && !arguments.TryGetProperty("formatting", out _))
        {
            throw new McpFailure("FormattingConsentRequired: diagnostic repairs require explicit formatting consent; use the discovered requiredFormatting.", -32602) { FailureKind = "FormattingConsentRequired" };
        }
    }

    static void ValidateArgument(string name, JsonProperty property)
    {
        var schema = McpToolSchemas.Argument(name, property.Name);
        var expected = schema["type"]!.GetValue<string>();
        if (!MatchesArgumentType(property.Value, expected))
        {
            throw new McpFailure($"'{property.Name}' must be {expected}.", -32602);
        }

        if (schema["enum"] is { } choices && !choices.AsArray().Any(choice => choice!.GetValue<string>() == property.Value.GetString()))
        {
            throw new McpFailure($"Unsupported value for '{property.Name}'.", -32602);
        }
    }

    static bool MatchesArgumentType(JsonElement value, string expected) => expected switch
    {
        "array" => value.ValueKind == JsonValueKind.Array,
        "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _),
        "object" => value.ValueKind == JsonValueKind.Object,
        _ => value.ValueKind == JsonValueKind.String
    };

    static McpToolDefinition[] WithReleaseBaselinePins(McpToolDefinition[] tools) => [.. tools.Select(tool =>
        tool.Name.StartsWith("propose", StringComparison.Ordinal) || tool.Name == "expand-layout" || tool.Name == "apply" || tool.Name == "read-proposal"
            ? tool with { Properties = [.. tool.Properties, "expectedReleaseBaselineRevision"] } : tool)];

    // Apply and recovery replace or restore workspace source and state. Journaling supports recovery;
    // hosts still need accurate mutation hints when deciding whether to ask for confirmation.
    static object Annotations(McpToolDefinition tool)
    {
        var writesWorkspace = tool.Name == "apply" || tool.Name == "recover-workspace";
        return new { readOnlyHint = !writesWorkspace, destructiveHint = writesWorkspace, openWorldHint = false };
    }
}
