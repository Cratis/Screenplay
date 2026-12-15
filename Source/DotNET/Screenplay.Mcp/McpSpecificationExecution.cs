// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp;

sealed record McpSpecificationResult(string Address, string SemanticId, string Outcome, string? ExecutionOutcome)
{
    public string[] Failures { get; init; } = [];
    public string? Capability { get; init; }
    public string? Reason { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Members { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Unevaluated { get; init; }
}
sealed record McpSpecificationReport(string SourceRevision, string Outcome, int Discovered, int Selected, int Executed, int Passed, int Failed, int Unsupported, Diagnostic[] Diagnostics, SemanticPlanIssue[] PlanIssues, McpSpecificationResult[] Results);

sealed record McpSpecificationSelection(string? Specification = null, string? Scope = null, IReadOnlySet<DocumentId>? Documents = null)
{
    internal string? SliceName { get; init; }
}
sealed record McpRuleExecution(ISemanticBodyExecutionProviderFactory? Factory, CancellationToken CancellationToken);
sealed record McpSpecificationRun(SemanticCompilation Compilation, SemanticExecutionPlanCompilation Admitted, SemanticSpecificationRunner Runner, bool Verbose);

internal static partial class McpSpecificationExecution
{
    internal static McpSpecificationReport Run(ScreenplayWorkspace workspace, string? specification = null, string? scope = null, bool verbose = false) =>
        Run(workspace, new McpSpecificationSelection(specification, scope), new McpRuleExecution(null, default), verbose);

    internal static McpSpecificationReport Run(ScreenplayWorkspace workspace, McpSpecificationSelection selection, McpRuleExecution execution, bool verbose = false)
    {
        var (specification, scope, documents) = selection;
        var source = McpWorkspaceAnalysis.For(workspace).Source;
        var revision = source.SourceRevision;
        if (!workspace.Compilation.Success)
        {
            return new(revision, "unbound", source.Index.Declarations.Count(declaration => declaration.Kind == "Specification"), 0, 0, 0, 0, 0, [.. workspace.Compilation.Diagnostics], [], []);
        }

        var compilation = workspace.Compilation.Value!;
        var declarations = workspace.IdentityCatalog.Semantics.Where(assignment => assignment.Address.Kind == SemanticKind.Specification)
            .Where(assignment => documents is null || compilation.SourceMap.Entries.Any(entry => entry.SemanticId == assignment.Id && entry.Role == SemanticSourceMapRole.Declaration && documents.Contains(entry.Span.Document)))
            .Select(assignment => (assignment.Id, Address: Address(assignment.Address)))
            .OrderBy(assignment => assignment.Address, StringComparer.Ordinal).ToArray();
        var selected = declarations.Where(assignment =>
            (specification is null || assignment.Address == specification || assignment.Id.ToString() == specification || TableAddress(compilation, assignment.Id, assignment.Address) == specification) &&
            (scope is null || assignment.Address == scope || assignment.Address.StartsWith($"{scope}.", StringComparison.Ordinal) || TableAddress(compilation, assignment.Id, assignment.Address) == scope)).ToArray();
        var sliceName = selection.SliceName;
        var cancellation = execution.CancellationToken;
        if (sliceName is not null) cancellation.ThrowIfCancellationRequested();
        using var bodyRun = new SemanticBodyExecutionRun(execution.Factory, compilation.Model.Application, execution.Factory is null ? [] : McpRuleBodies.Resolve(workspace), cancellation);
        var (lifecycle, lifecycleCount) = sliceName is null
            ? Lifecycle(compilation, bodyRun.Evaluator, selection, cancellation)
            : SliceGraph(compilation, bodyRun.Evaluator, sliceName, cancellation);
        if (sliceName is null && (specification is not null || scope is not null) && selected.Length == 0 && lifecycle.Length == 0)
        {
            throw new McpFailure("UnknownSpecificationSelection: no specification matches the exact address, semantic id or scope.", -32602);
        }

        var admitted = SemanticExecutionPlan.CompileForSpecifications(compilation.Model);
        var context = new McpSpecificationRun(compilation, admitted, new SemanticSpecificationRunner(bodyRun.Evaluator).WithCancellation(execution.CancellationToken), verbose);
        var results = selected.Select(assignment =>
            {
                if (sliceName is not null) cancellation.ThrowIfCancellationRequested();
                return Evaluate(context, assignment);
            })
            .Concat(lifecycle.Select(result => new McpSpecificationResult($"{result.Owner}.{result.Name}", string.Empty, result.Passed ? "passed" : "failed", result.Passed ? "accepted" : "rejected")
            {
                Failures = [.. result.Failures.Distinct(StringComparer.Ordinal)],
                Unevaluated = result.Unevaluated.IsEmpty ? null : result.Unevaluated.ToArray()
            }))
            .ToArray();
        var passed = results.Count(result => result.Outcome == "passed");
        var failed = results.Count(result => result.Outcome == "failed");
        var unsupportedCount = results.Count(result => result.Outcome == "unsupported");
        var outcome = Outcome(failed == 0, unsupportedCount > 0 || admitted.Plan is null);

        return new(revision, outcome, declarations.Length + lifecycleCount, results.Length, passed + failed, passed, failed, unsupportedCount, [.. workspace.Compilation.Diagnostics], [.. admitted.Issues, .. admitted.UnselectedIssues], results);
    }

    static (SemanticLifecycleSpecificationResult[] Results, int Total) Lifecycle(SemanticCompilation compilation, ISemanticEvaluator evaluator, McpSpecificationSelection selection, CancellationToken cancellation)
    {
        var (specification, scope, documents) = selection;
        var all = SemanticLifecycleRunner.RunAll(compilation.Model, evaluator, cancellation)
            .Concat(GraphResults(SemanticGraphRunner.RunCompiled(compilation.Model, evaluator, null, cancellation))).ToArray();
        return ([.. all.Where(result => documents is null && (specification is null || $"{result.Owner}.{result.Name}" == specification) &&
            (scope is null || result.Owner == scope || $"{result.Owner}.{result.Name}".StartsWith($"{scope}.", StringComparison.Ordinal)))], all.Length);
    }

    static (SemanticLifecycleSpecificationResult[] Results, int Total) SliceGraph(SemanticCompilation compilation, ISemanticEvaluator evaluator, string sliceName, CancellationToken cancellation) =>
        ([.. GraphResults(SemanticGraphRunner.RunCompiled(compilation.Model, evaluator, sliceName, cancellation))], compilation.Model.Application.GraphSpecifications.Length);

    static IEnumerable<SemanticLifecycleSpecificationResult> GraphResults(IEnumerable<SemanticGraphSpecificationResult> results) =>
        results.Select(result => new SemanticLifecycleSpecificationResult(result.Owner, result.Name, result.Failures));

    static string? TableAddress(SemanticCompilation compilation, SemanticId id, string address) =>
        compilation.SpecificationOrigins.TryGetValue(id, out var origin) && origin.Case is not null
            ? address[..^origin.Effective.Name.Length] + origin.Authored.Name : null;

    static string Outcome(bool passed, bool unsupported) => (passed, unsupported) switch
    {
        (false, _) => "failed",
        (true, true) => "unsupported",
        _ => "passed"
    };

    static string Address(SemanticAddress address) => string.Join('.', address.Parts.Where(part => part.Kind != SemanticAddressPartKind.Application).Select(part => part.Key));
}
