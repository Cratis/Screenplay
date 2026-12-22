// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Completeness;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Mcp;

static class McpModelQueries
{
    internal static object Describe(McpSnapshot snapshot, int fileCount, JsonElement arguments)
    {
        var declarations = snapshot.Index.Declarations.ToArray();
        var view = McpJson.OptionalString(arguments, "view") ?? "summary";
        if (view == "summary")
        {
            return new
            {
                snapshot.Compilation.Success,
                snapshot.SourceRevision,
                fileCount,
                reactionProductionMode = snapshot.Compilation.Value?.ReactionProductionMode?.ToString(),
                reactionProductionReadiness = "Explicit Atomic mode is admitted by ESM v22; absence retains legacy per-fact semantics. Target realization requires separate v22 admission.",
                commandReadMode = snapshot.Compilation.Value?.CommandReadMode?.ToString(),
                commandReadReadiness = "Explicit Protected mode admits eligible command reads and read paths in require and produces mappings (ESM v25). Missing required read-model state rejects with Validation; matching intervening facts return Conflict/DecisionStateChanged. Without a preamble or with explicit Legacy the legacy read refusals remain. Explicit Legacy is a source preview and is not yet admitted by an ESM version. Target realization requires separate version admission.",
                describedCommandCount = declarations.Count(declaration => declaration.Syntax is Syntax.CommandSyntax { Handler: { Implementation: not null, File: null, Code: null } }),
                describedCommandReadiness = "Pending command handlers (PLAY0695) and resolved, language-tagged file/inline handlers with unconditional produces are admitted by ESM v23. Body-reaching reference execution is Unsupported (ImplementationBody), including attached bodies. Target realization requires separate v23 admission.",
                syntaxOnly = snapshot.Index.Readiness.ModelSyntaxOnly,
                executionReadiness = snapshot.Index.Readiness.ModelExecutionReadiness,
                declarationCount = declarations.Length,
                moduleCount = declarations.Count(declaration => declaration.Kind == "Module"),
                featureCount = declarations.Count(declaration => declaration.Kind == "Feature"),
                sliceCount = declarations.Count(declaration => declaration.Kind == "Slice"),
                referenceCount = snapshot.Index.References.Count(),
                diagnostics = DiagnosticSummary(snapshot),
                navigation = "Use view=children with parent address, search-declarations, declaration-details, and find-references for bounded navigation."
            };
        }

        var parent = McpJson.OptionalString(arguments, "parent") ?? string.Empty;
        var candidates = declarations.Where(declaration => string.Join('.', declaration.Scope) == parent);
        if (view == "children")
        {
            candidates = candidates.Where(declaration => declaration.Kind == "Module" || declaration.Kind == "Feature" || declaration.Kind == "Slice");
        }
        else if (view != "declarations")
        {
            throw new McpFailure("Application view must be summary, children, or declarations.", -32602);
        }

        return Result(snapshot, candidates, arguments, declarations.Length);
    }

    internal static object Find(McpSnapshot snapshot, JsonElement arguments)
    {
        var name = McpJson.RequiredString(arguments, "name");
        var includeContent = McpJson.Boolean(arguments, "includeContent");
        var matches = Filter(DerivedMatches(snapshot.Index.Declarations, name), arguments).Where(declaration => declaration.Case is not null || declaration.Name == name || declaration.Address == name);
        var page = includeContent
            ? McpPaging.BoundedSourcePage(matches, arguments, snapshot.SourceRevision)
            : McpPaging.Page(matches, McpReadResults.Summary, arguments, snapshot.SourceRevision);
        return new
        {
            snapshot.Compilation.Success,
            snapshot.SourceRevision,
            diagnostics = DiagnosticSummary(snapshot),
            page.TotalCount,
            page.Offset,
            page.NextOffset,
            matches = page.Items
        };
    }

    internal static object Search(McpSnapshot snapshot, JsonElement arguments)
    {
        var declarations = snapshot.Index.Declarations.ToArray();
        var candidates = declarations.AsEnumerable();
        var query = McpJson.OptionalString(arguments, "name");
        var match = McpJson.OptionalString(arguments, "match") ?? "exact";
        if (query is not null)
        {
            candidates = (match == "exact" ? DerivedMatches(candidates, query) : candidates).Where(declaration => declaration.Case is not null || Matches(declaration, query, match));
        }
        else if (match != "exact" && match != "prefix" && match != "contains")
        {
            throw new McpFailure("Match must be exact, prefix, or contains.", -32602);
        }

        return Result(snapshot, candidates, arguments, declarations.Length);
    }

    internal static object Diagnostics(McpSnapshot snapshot, int fileCount, JsonElement arguments)
    {
        var checks = CompletenessChecks.None;
        if (McpJson.OptionalString(arguments, "checks") is { } value && !CompletenessChecks.TryParse(value, out checks))
        {
            throw new McpFailure($"Unknown completeness check in '{value}'. Expected comma-separated names from: {string.Join(", ", CompletenessChecks.AcceptedNames.Where(name => !name.StartsWith("PLAY", StringComparison.Ordinal)))}, or their diagnostic codes.", -32602);
        }

        var additional = snapshot.Completeness(checks);
        var all = snapshot.Compilation.Diagnostics.Concat(additional).ToArray();
        var errorCount = snapshot.Compilation.Diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var completenessStatus = checks.Selected.Count > 0 && errorCount > 0
            ? $"completeness checks skipped: the model has {errorCount} error(s)" : null;
        var scope = McpJson.OptionalString(arguments, "scope");
        ScopedDiagnosticResult? selection = null;
        if (scope is not null && !ScopedDiagnostics.TryValidate(snapshot, scope, checks, out selection, out var scopeError))
        {
            throw new McpFailure(scopeError.Message, -32602);
        }
        var diagnostics = selection?.Diagnostics.AsEnumerable() ?? all;
        if (McpJson.OptionalString(arguments, "document") is { } document)
        {
            diagnostics = diagnostics.Where(diagnostic => diagnostic.Location.Path == document);
        }

        if (selection is null)
        {
            var result = new
            {
                snapshot.Compilation.Success,
                snapshot.SourceRevision,
                fileCount,
                summary = DiagnosticSummary(all),
                page = McpPaging.Page(diagnostics, arguments, snapshot.SourceRevision)
            };
            return WithCompleteness(result, checks, completenessStatus);
        }

        var scopedResult = new
        {
            success = !selection.Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error),
            wholeApplicationSuccess = snapshot.Compilation.Success,
            snapshot.SourceRevision,
            fileCount,
            scope,
            selection.DeclarationCount,
            selection.DependentDeclarationCount,
            selection.AffectedScopes,
            selection.UnresolvedEventConsumers,
            selection.PossiblyAffectedReferenceCount,
            selection.DependencyCoverage,
            summary = DiagnosticSummary(selection.Diagnostics),
            page = McpPaging.Page(diagnostics, arguments, snapshot.SourceRevision)
        };
        return WithCompleteness(scopedResult, checks, completenessStatus);
    }

    internal static object DiagnosticSummary(McpSnapshot snapshot) => DiagnosticSummary(snapshot.Compilation.Diagnostics);

    internal static object DiagnosticSummary(IEnumerable<Diagnostic> selected)
    {
        var diagnostics = selected.ToArray();
        return new
        {
            total = diagnostics.Length,
            errors = diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error),
            warnings = diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning),
            information = diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Information)
        };
    }

    internal static IEnumerable<McpDeclaration> Filter(IEnumerable<McpDeclaration> declarations, JsonElement arguments)
    {
        if (McpJson.OptionalString(arguments, "kind") is { } kind)
        {
            declarations = declarations.Where(declaration => declaration.Kind == kind);
        }

        if (McpJson.OptionalString(arguments, "document") is { } document)
        {
            declarations = declarations.Where(declaration => declaration.Locations.Any(location => location.Path == document));
        }

        if (McpJson.OptionalString(arguments, "scope") is { } scope)
        {
            var segments = scope.Length == 0 ? [] : scope.Split('.');
            var descendants = McpJson.Boolean(arguments, "descendants", true);
            declarations = declarations.Where(declaration => declaration.Scope.Take(segments.Length).SequenceEqual(segments, StringComparer.Ordinal) &&
                (descendants || declaration.Scope.Length == segments.Length));
        }

        return declarations;
    }

    static IEnumerable<McpDeclaration> DerivedMatches(IEnumerable<McpDeclaration> declarations, string query) => declarations.Select(declaration =>
    {
        if (declaration.Syntax is not Syntax.Specifications.SpecificationSyntax table) return declaration;
        var row = table.Cases.FirstOrDefault(row => $"{table.Name}_{row.Name}" == query || string.Join('.', declaration.Scope.Append($"{table.Name}_{row.Name}")) == query);

        return row is null ? declaration : declaration with { Case = row.Name };
    });

    static object WithCompleteness(object result, CompletenessChecks checks, string? status)
    {
        if (checks.Selected.Count == 0)
        {
            return result;
        }

        var response = JsonSerializer.SerializeToNode(result, McpJson.Options)!.AsObject();
        response["completenessStatus"] = status;
        response["completenessCoverage"] = "structure only; a finding is a prompt to look";
        return response;
    }

    static object Result(McpSnapshot snapshot, IEnumerable<McpDeclaration> candidates, JsonElement arguments, int population)
    {
        var filtered = Filter(candidates, arguments).OrderBy(declaration => declaration.Address, StringComparer.Ordinal).ThenBy(declaration => declaration.Kind, StringComparer.Ordinal);
        return new
        {
            snapshot.Compilation.Success,
            snapshot.SourceRevision,
            population,
            diagnostics = DiagnosticSummary(snapshot),
            page = McpPaging.Page(filtered, McpReadResults.Summary, arguments, snapshot.SourceRevision)
        };
    }

    static bool Matches(McpDeclaration declaration, string query, string match) => match switch
    {
        "exact" => declaration.Name == query || declaration.Address == query,
        "prefix" => declaration.Name.StartsWith(query, StringComparison.Ordinal) || declaration.Address.StartsWith(query, StringComparison.Ordinal),
        "contains" => declaration.Name.Contains(query, StringComparison.Ordinal) || declaration.Address.Contains(query, StringComparison.Ordinal),
        _ => throw new McpFailure("Match must be exact, prefix, or contains.", -32602)
    };
}
