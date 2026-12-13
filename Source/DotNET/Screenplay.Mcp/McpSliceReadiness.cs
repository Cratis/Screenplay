// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Indexing;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp;

sealed record McpReadinessStep(string Step, string Status, object? Evidence, string? Reason)
{
    internal static McpReadinessStep Unknown(string step, string reason, object? evidence = null) => new(step, "unknown", evidence, reason);

    internal static McpReadinessStep Check(string step, bool passed, object evidence, string failureReason) =>
        new(step, passed ? "pass" : "fail", evidence, passed ? null : failureReason);
}

static class McpSliceReadiness
{
    internal static object Read(McpSnapshot snapshot, JsonElement arguments, Lazy<ScreenplayWorkspace> workspace, McpRuleExecution execution)
    {
        var declarations = McpReviewSelection.Declarations(snapshot, arguments);
        var document = McpJson.OptionalString(arguments, "document");
        if (document is not null && !snapshot.Sources.ContainsKey(document))
            throw new McpFailure("Document must name a root-relative source path in the snapshot.", -32602);

        var slices = declarations.Where(declaration => declaration.Kind == "Slice" &&
                (document is null || declaration.Locations.Any(location => location.Path == document) ||
                 declarations.Any(child => child.Hierarchy.Contains(declaration.Owner) && child.Locations.Any(location => location.Path == document))))
            .OrderBy(slice => slice.Address, StringComparer.Ordinal).ToArray();
        var locatedIn = ScopedDiagnostics.SliceLocations(snapshot, slices);
        var admission = new McpSliceAdmission(arguments);
        var ambiguousNames = snapshot.Index.Declarations.Where(declaration => declaration.Kind == "Slice")
            .CountBy(declaration => declaration.Name, StringComparer.Ordinal).Where(pair => pair.Value > 1)
            .Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
        var specs = new McpSliceSpecifications(workspace, execution, McpJson.Boolean(arguments, "includeExecution"), ambiguousNames);
        var revision = snapshot.SourceRevision;
        var authored = snapshot.Compilation;
        object Project(McpDeclaration slice) => new
        {
            sliceAddress = slice.Address,
            sourceRevision = revision,
            steps = new[]
            {
                Authoring(Errors(authored.Diagnostics, slice, locatedIn)),
                Binding(authored.Success, workspace, slice, locatedIn),
                Obligations(snapshot, declarations, slice),
                specs.ForSlice(slice, authored.Success),
                admission.ForSlice(slice.Address, revision),
                McpReadinessStep.Unknown("implementations", "Implementation lock contract is not defined (Screenplay #307).")
            }
        };
        var page = McpPaging.BoundedSourcePage(slices, Project, arguments, revision);
        return new { authored.Success, sourceRevision = revision, diagnostics = McpModelQueries.DiagnosticSummary(snapshot), page };
    }

    static McpReadinessStep Authoring(string[] codes) => McpReadinessStep.Check(
        "authoring",
        codes.Length == 0,
        new { errorCount = codes.Length, diagnosticCodes = Distinct(codes) },
        "The slice has authoring errors.");

    static McpReadinessStep Binding(bool validSource, Lazy<ScreenplayWorkspace> workspace, McpDeclaration slice, Func<McpDeclaration, SourceLocation, bool> locatedIn)
    {
        const string step = "binds";
        if (!validSource) return McpReadinessStep.Unknown(step, "Authoring errors prevent workspace binding.");
        var compilation = workspace.Value.Compilation;
        if (compilation.Success) return McpReadinessStep.Check(step, true, new { workspaceBound = true }, string.Empty);
        var codes = Errors(compilation.Diagnostics, slice, locatedIn);
        return codes.Length == 0
            ? McpReadinessStep.Unknown(step, "Workspace binding failed without a diagnostic attributed to this slice.")
            : McpReadinessStep.Check(step, false, new { errorCount = codes.Length, diagnosticCodes = Distinct(codes) }, "The slice has binding errors.");
    }

    static McpReadinessStep Obligations(McpSnapshot snapshot, McpDeclaration[] declarations, McpDeclaration slice)
    {
        const string step = "obligations";
        try
        {
            var selected = declarations.Where(declaration => declaration == slice || declaration.Hierarchy.Contains(slice.Owner)).ToArray();
            var owed = SpecificationObligations.Evaluate(snapshot.Authoring, selected);
            var unmet = owed.Where(obligation => !obligation.Met).ToArray();
            var evidence = new { total = owed.Count, met = owed.Count - unmet.Length, unmetRuleIds = Distinct(unmet.Select(obligation => obligation.RuleId)) };
            return McpReadinessStep.Check(step, unmet.Length == 0, evidence, "At least one obligation has no matching authored specification.");
        }
        catch (InvalidWorkspaceAuthoring)
        {
            return McpReadinessStep.Unknown(step, "The workspace cannot establish authored specification coverage.");
        }
    }

    static string[] Errors(IEnumerable<Diagnostic> diagnostics, McpDeclaration slice, Func<McpDeclaration, SourceLocation, bool> locatedIn) =>
        [.. diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && locatedIn(slice, diagnostic.Location)).Select(diagnostic => diagnostic.Code)];

    static string[] Distinct(IEnumerable<string> values) => [.. values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
