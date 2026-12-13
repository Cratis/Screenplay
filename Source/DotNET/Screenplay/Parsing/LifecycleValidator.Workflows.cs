// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal sealed partial class LifecycleValidator
{
    static readonly Dictionary<WorkflowNodeKind, string[]> _outlets = new()
    {
        [WorkflowNodeKind.Trigger] = ["next"],
        [WorkflowNodeKind.Action] = ["next", "failed", "refused"],
        [WorkflowNodeKind.Wait] = ["resumed", "expired"],
        [WorkflowNodeKind.Approval] = ["approved", "rejected", "expired"],
        [WorkflowNodeKind.ForEach] = ["each", "completed"],
        [WorkflowNodeKind.Join] = ["next"]
    };

    static readonly HashSet<string> _reservedOutlets = [with(StringComparer.Ordinal), "next", "failed", "refused", "resumed", "expired", "approved", "rejected", "each", "completed"];

    static bool UsesAbilityOutlets(WorkflowNodeSyntax node) =>
        node.NodeKind == WorkflowNodeKind.Compute || (node.NodeKind == WorkflowNodeKind.Action && node.Command?.Contains('.', StringComparison.Ordinal) == true);

    static bool NeedsExpiry(WorkflowNodeSyntax node) =>
        node.NodeKind == WorkflowNodeKind.Approval || (node.NodeKind == WorkflowNodeKind.Wait && node.Duration is null);

    void ValidateWorkflow(WorkflowSyntax workflow)
    {
        var nodes = workflow.Nodes.GroupBy(node => node.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        if (workflow.Subject.Length > 0 && !_names.ReadModels.Contains(workflow.Subject))
        {
            _context.Error(DiagnosticCodes.UnknownWorkflowReference, $"Workflow '{workflow.Name}' is for read model '{workflow.Subject}', which is not declared.", workflow.DirectiveLocations.GetValueOrDefault("for", workflow.Location));
        }

        if (!workflow.Nodes.Any(node => node.NodeKind == WorkflowNodeKind.Trigger))
        {
            _context.Error(DiagnosticCodes.WorkflowWithoutTrigger, $"Workflow '{workflow.Name}' has no trigger, so nothing starts a run.", workflow.Location);
        }

        var incoming = nodes.Keys.ToDictionary(name => name, _ => 0, StringComparer.Ordinal);
        var graph = new WorkflowEdges(nodes, incoming);
        foreach (var node in workflow.Nodes)
        {
            ValidateNode(workflow, node, graph);
        }

        WarnOnUnreachableNodes(workflow, nodes);

        foreach (var join in workflow.Nodes.Where(node => node.NodeKind == WorkflowNodeKind.Join && incoming.GetValueOrDefault(node.Name) == 1))
        {
            _context.Add(new(DiagnosticSeverity.Information, DiagnosticCodes.WorkflowJoinWithOneBranch, $"Join '{join.Name}' has a single incoming branch, so it joins nothing.", join.Location));
        }
    }
    void WarnOnUnreachableNodes(WorkflowSyntax workflow, Dictionary<string, WorkflowNodeSyntax> nodes)
    {
        var reached = ReachableFrom(
            workflow.Nodes.Where(node => node.NodeKind == WorkflowNodeKind.Trigger).Select(node => node.Name),
            current => nodes[current].Edges.Select(edge => edge.Target).Where(nodes.ContainsKey));
        foreach (var node in workflow.Nodes.Where(node => !reached.Contains(node.Name)))
        {
            _context.Warning(DiagnosticCodes.UnreachableWorkflowNode, $"Node '{node.Name}' of workflow '{workflow.Name}' can never be reached from a trigger.", node.Location);
        }
    }

    void ValidateNode(WorkflowSyntax workflow, WorkflowNodeSyntax node, WorkflowEdges graph)
    {
        ValidateReferences(workflow, node);
        var seenOutlets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edge in node.Edges)
        {
            if (!seenOutlets.Add(edge.Outlet))
            {
                _context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Node '{node.Name}' leaves by outlet '{edge.Outlet}' more than once.", edge.Location);
            }

            ValidateOutlet(node, edge);
            ValidateTarget(workflow, node, edge, graph);
        }

        ValidateNodeRequirements(node);
    }

    void ValidateOutlet(WorkflowNodeSyntax node, WorkflowEdgeSyntax edge)
    {
        if (node.NodeKind == WorkflowNodeKind.Decide)
        {
            ValidateDecisionOutlet(node, edge);
            return;
        }

        // Ability outlets and compute outlets are checked by the InvocationValidator against the declared outcomes.
        if (!UsesAbilityOutlets(node) && !_outlets[node.NodeKind].Contains(edge.Outlet))
        {
            _context.Error(DiagnosticCodes.UnknownWorkflowOutlet, $"A {node.NodeKind.ToString().ToLowerInvariant()} node has no outlet '{edge.Outlet}'; its outlets are {string.Join(", ", _outlets[node.NodeKind])}.", edge.Location);
            return;
        }

        if (edge.Target.Length == 0)
        {
            _context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Outlet '{edge.Outlet}' of node '{node.Name}' needs a target: '{edge.Outlet} -> <Node>'.", edge.Location);
        }
    }

    void ValidateDecisionOutlet(WorkflowNodeSyntax node, WorkflowEdgeSyntax edge)
    {
        if (_reservedOutlets.Contains(edge.Outlet))
        {
            _context.Error(DiagnosticCodes.UnknownWorkflowOutlet, $"Outlet '{edge.Outlet}' is reserved for other node kinds; a decide node names its own outlets.", edge.Location);
        }

        if (edge.Target.Length == 0)
        {
            _context.Error(DiagnosticCodes.WorkflowDecisionOutletWithoutTarget, $"Outlet '{edge.Outlet}' of decide node '{node.Name}' leads nowhere.", edge.Location);
        }
    }

    void ValidateTarget(WorkflowSyntax workflow, WorkflowNodeSyntax node, WorkflowEdgeSyntax edge, WorkflowEdges graph)
    {
        if (edge.Target.Length == 0)
        {
            return;
        }

        if (!graph.Nodes.TryGetValue(edge.Target, out var target))
        {
            _context.Error(DiagnosticCodes.UnknownWorkflowNode, $"Outlet '{edge.Outlet}' of node '{node.Name}' leads to '{edge.Target}', which workflow '{workflow.Name}' does not declare.", edge.Location);
            return;
        }

        graph.Incoming[edge.Target]++;
        if (target.NodeKind == WorkflowNodeKind.Trigger)
        {
            _context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Trigger '{target.Name}' starts a run; no edge can lead to it.", edge.Location);
        }
    }

    void ValidateNodeRequirements(WorkflowNodeSyntax node)
    {
        if (node.NodeKind == WorkflowNodeKind.Decide && node.Edges.Count() != 2)
        {
            _context.Error(DiagnosticCodes.WorkflowDecisionOutletWithoutTarget, $"Decide node '{node.Name}' needs exactly two outlets: the first is taken when the condition holds, the second when it does not.", node.Location);
        }

        if (NeedsExpiry(node) && node.ExpiresAfter is null)
        {
            _context.Warning(DiagnosticCodes.WorkflowWithoutExpiry, $"{(node.NodeKind == WorkflowNodeKind.Approval ? "Approval" : "Wait")} '{node.Name}' has no 'expires after', so a run can wait forever.", node.Location);
        }
    }

    readonly record struct WorkflowEdges(Dictionary<string, WorkflowNodeSyntax> Nodes, Dictionary<string, int> Incoming);
}
