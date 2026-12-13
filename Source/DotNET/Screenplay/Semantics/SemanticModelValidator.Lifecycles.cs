// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    // ESM v36 constructs: state machines and workflows. A v36 model contains one; a model before v36 contains none.
    internal static bool UsesLifecycles(SemanticApplication application) =>
        !application.StateMachines.IsDefaultOrEmpty || !application.Workflows.IsDefaultOrEmpty;

    internal static string[] Outlets(SemanticWorkflowNodeKind kind) => kind switch
    {
        SemanticWorkflowNodeKind.Trigger or SemanticWorkflowNodeKind.Join => ["next"],
        SemanticWorkflowNodeKind.Action => ["next", "failed", "refused"],
        SemanticWorkflowNodeKind.Wait => ["resumed", "expired"],
        SemanticWorkflowNodeKind.Approval => ["approved", "rejected", "expired"],
        SemanticWorkflowNodeKind.ForEach => ["each", "completed"],
        _ => []
    };

    static void ValidateLifecycleVersion(SemanticApplication application, SemanticVersion version) =>
        ValidateFeatureVersion(
            UsesLifecycles(application),
            version,
            SemanticVersion.V36,
            "An ESM v36 model must declare a state machine or a workflow.",
            "State machines and workflows require ESM v36.");

    private sealed partial class ValidationContext
    {
        void ValidateLifecycles(SemanticApplication application)
        {
            RequireObjects(application.StateMachines, nameof(application.StateMachines), "state machine");
            RequireObjects(application.Workflows, nameof(application.Workflows), "workflow");
            RejectDuplicateNames(application.StateMachines.Select(_ => _.Name), "state machine");
            RejectDuplicateNames(application.Workflows.Select(_ => _.Name), "workflow");
            foreach (var machine in application.StateMachines) ValidateStateMachine(application, machine);
            foreach (var workflow in application.Workflows) ValidateWorkflow(application, workflow);
        }

        void ValidateWorkflow(SemanticApplication application, SemanticWorkflow workflow)
        {
            var where = $"workflow '{workflow.Name}'";
            if (!_readModels.TryGetValue(workflow.Subject, out var subject)) throw new InvalidSemanticContract($"The {where} is for an unknown read model.");
            RejectDuplicateNames(workflow.Nodes.Select(_ => _.Name), $"node of {where}");
            if (!workflow.Nodes.Any(node => node.Kind == SemanticWorkflowNodeKind.Trigger)) throw new InvalidSemanticContract($"The {where} has no trigger.");
            var nodes = workflow.Nodes.ToDictionary(node => node.Name, StringComparer.Ordinal);
            var properties = Properties(subject.Properties);
            var scope = new WorkflowNodeScope(application.StateMachines, properties, LifecycleNodeResults(workflow));
            foreach (var node in workflow.Nodes) ValidateWorkflowNode(node, $"node '{node.Name}' of {where}", scope);
            foreach (var specification in workflow.Specifications) ValidateLifecycleSpecification(specification, where, nodes.Keys, null);
            ValidateWorkflowEdges(workflow, nodes, where);
        }

        void ValidateWorkflowEdges(SemanticWorkflow workflow, Dictionary<string, SemanticWorkflowNode> nodes, string where)
        {
            var seen = new HashSet<(string, string)>();
            foreach (var edge in workflow.Edges)
            {
                ValidateWorkflowEdge(edge, nodes, seen, where);
            }
        }

        void ValidateWorkflowEdge(SemanticWorkflowEdge edge, Dictionary<string, SemanticWorkflowNode> nodes, HashSet<(string, string)> seen, string where)
        {
            if (!nodes.TryGetValue(edge.From, out var from) || !nodes.TryGetValue(edge.To, out var to)) throw new InvalidSemanticContract($"An edge of {where} names an unknown node.");
            if (!seen.Add((edge.From, edge.Outlet))) throw new InvalidSemanticContract($"Node '{edge.From}' of {where} leaves by outlet '{edge.Outlet}' more than once.");
            if (to.Kind == SemanticWorkflowNodeKind.Trigger) throw new InvalidSemanticContract($"An edge of {where} leads to trigger '{to.Name}'.");
            if (!IsWorkflowOutlet(from, edge.Outlet)) throw new InvalidSemanticContract($"Node '{edge.From}' of {where} has no outlet '{edge.Outlet}'.");
        }

        bool IsWorkflowOutlet(SemanticWorkflowNode from, string outlet) => from.Kind switch
        {
            SemanticWorkflowNodeKind.Decision => from.WhenTrue == outlet || from.WhenFalse == outlet,
            SemanticWorkflowNodeKind.Compute => outlet.Length > 0,
            SemanticWorkflowNodeKind.Action when from.Ability is not null => AbilityOutlet(from, outlet),
            _ => Outlets(from.Kind).Contains(outlet)
        };

        bool AbilityNamed(string? written) =>
            written?.Split('.') is [var system, var ability] &&
            _eventRoutesApplication.Systems.Any(candidate => candidate.Name == system && candidate.Abilities.Any(declared => declared.Name == ability));

        bool AbilityOutlet(SemanticWorkflowNode node, string outlet) =>
            string.Equals(outlet, "next", StringComparison.Ordinal) || string.Equals(outlet, "failed", StringComparison.Ordinal) || (outlet == "expired" && node.ExpiresAfter is not null) ||
            _eventRoutesApplication.Systems.FirstOrDefault(system => system.Id == node.System)?.Abilities.FirstOrDefault(ability => ability.Name == node.Ability)?.Outcomes.Contains(outlet) == true;

        void ValidateLifecycleSpecification(SemanticLifecycleSpecification specification, string where, IEnumerable<string>? nodes, IEnumerable<string>? states)
        {
            RejectDuplicateNames([specification.Name], $"specification of {where}");
            if (specification.Given.Concat(specification.WhenAppended is null ? [] : [specification.WhenAppended]).Any(step => !_events.ContainsKey(step.EventContract)))
            {
                throw new InvalidSemanticContract($"A specification of {where} names an unknown event.");
            }

            if (specification.Outcomes.Any(outcome => nodes?.Contains(outcome.Node) != true))
            {
                throw new InvalidSemanticContract($"A specification of {where} states an outcome for an unknown node.");
            }

            foreach (var expectation in specification.Then)
            {
                var valid = expectation.Kind switch
                {
                    SemanticLifecycleExpectationKind.State => states?.Contains(expectation.Target ?? string.Empty) == true,
                    SemanticLifecycleExpectationKind.Sends => _commands.ContainsKey(expectation.Command),
                    SemanticLifecycleExpectationKind.Starts => expectation.Target is not null,
                    SemanticLifecycleExpectationKind.Invokes => _semanticVersion.IsAtLeast(SemanticVersion.V51) && AbilityNamed(expectation.Target),
                    SemanticLifecycleExpectationKind.Completes => nodes is not null,
                    _ => nodes?.Contains(expectation.Target ?? string.Empty) == true
                };
                if (!valid) throw new InvalidSemanticContract($"A specification of {where} holds an expectation that does not apply.");
            }
        }
    }
}
