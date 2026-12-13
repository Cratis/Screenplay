// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp;

sealed class McpSliceSpecifications(Lazy<ScreenplayWorkspace> workspace, McpRuleExecution execution, bool includeExecution, ISet<string> ambiguousNames)
{
    const string Step = "specs";

    internal McpReadinessStep ForSlice(McpDeclaration slice, bool validSource)
    {
        if (!includeExecution) return McpReadinessStep.Unknown(Step, "Specification execution was not requested; set includeExecution to true.");
        if (!validSource || !workspace.Value.Compilation.Success) return McpReadinessStep.Unknown(Step, "The workspace did not bind; specifications cannot run.");
        var graphs = workspace.Value.Compilation.Value!.Model.Application.GraphSpecifications;
        if (ambiguousNames.Contains(slice.Name) && !graphs.IsDefaultOrEmpty && graphs.Any(graph => graph.Owner == slice.Name))
            return McpReadinessStep.Unknown(Step, "Graph specifications cannot be attributed to a unique slice of this name.");

        try
        {
            var run = McpSpecificationExecution.Run(workspace.Value, new(Scope: slice.Address) { SliceName = slice.Name }, execution);
            if (execution.CancellationToken.IsCancellationRequested)
                return McpReadinessStep.Unknown(Step, "Specification execution was cancelled before it completed.");

            var evidence = new { run.Selected, run.Passed, run.Failed, run.Unsupported };
            if (run.Selected == 0) return McpReadinessStep.Unknown(Step, "No executable specifications were selected for this slice.", evidence);
            if (run.Unsupported > 0 || run.Outcome == "unsupported" || run.Results.Any(result => result.Unevaluated is { Length: > 0 }))
                return McpReadinessStep.Unknown(Step, "The runner did not support all selected specification steps.", evidence);
            return McpReadinessStep.Check(Step, run.Failed == 0, evidence, "At least one specification failed.");
        }
        catch (TimeoutException)
        {
            return TimedOut();
        }
        catch (SemanticCommandBodyFaultException fault) when (fault.Kind == SemanticCommandBodyFaultKind.TimedOut)
        {
            return TimedOut();
        }
        catch (OperationCanceledException) when (execution.CancellationToken.IsCancellationRequested)
        {
            return McpReadinessStep.Unknown(Step, "Specification execution was cancelled before it completed.");
        }
    }

    static McpReadinessStep TimedOut() => McpReadinessStep.Unknown(Step, "Specification execution timed out before it completed.", new { outcome = "timedOut" });
}
