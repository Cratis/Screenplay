// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static void CheckLifecycleTrigger(LifecycleSpecificationSyntax specification, (StateMachineSyntax? Machine, WorkflowSyntax? Workflow) owner, Action<string, SourceLocation> fail)
        {
            if (specification.WhenAppended is not null) return;
            if (owner.Workflow is not null && specification.WhenStarted is null)
            {
                fail("A workflow specification states 'when append <Event>' or 'when start <key>'.", specification.Location);
            }

            if (owner.Machine is not null)
            {
                fail("A state machine specification states 'when append <Event>'.", specification.Location);
            }
        }

        static ImmutableArray<SemanticLifecycleOutcome> BindLifecycleOutcomes(
            IEnumerable<LifecycleOutcomeSyntax> stated,
            Dictionary<string, WorkflowNodeSyntax>? nodes,
            Action<string, SourceLocation> fail)
        {
            var outcomes = ImmutableArray.CreateBuilder<SemanticLifecycleOutcome>();
            foreach (var outcome in stated)
            {
                if (LifecycleOutcomeError(outcome, nodes) is { } message) fail(message, outcome.Location);
                else outcomes.Add(new(outcome.Node, outcome.Outlet));
            }

            return outcomes.ToImmutable();
        }

        static string? LifecycleOutcomeError(LifecycleOutcomeSyntax outcome, Dictionary<string, WorkflowNodeSyntax>? nodes)
        {
            if (nodes is null) return "Outcomes belong to workflow specifications.";
            if (!nodes.TryGetValue(outcome.Node, out var node)) return $"Outcome names node '{outcome.Node}', which the workflow does not declare.";
            if (node.NodeKind is WorkflowNodeKind.Trigger or WorkflowNodeKind.Decide or WorkflowNodeKind.Join) return $"Node '{outcome.Node}' takes no stated outcome.";
            return LifecycleOutlets(node).Contains(outcome.Outlet) ? null : $"Node '{outcome.Node}' has no outlet '{outcome.Outlet}'.";
        }

        static IEnumerable<string> LifecycleOutlets(WorkflowNodeSyntax node) => node.NodeKind == WorkflowNodeKind.Action
            ? ActionLifecycleOutlets(node)
            : OtherLifecycleOutlets(node);

        static IEnumerable<string> ActionLifecycleOutlets(WorkflowNodeSyntax node) => IsAbilityTarget(node.Command)
            ? [.. node.Edges.Select(edge => edge.Outlet), "next", "failed"]
            : ["next", "failed", "refused"];

        static IEnumerable<string> OtherLifecycleOutlets(WorkflowNodeSyntax node) => node.NodeKind switch
        {
            WorkflowNodeKind.Compute => [.. node.Edges.Select(edge => edge.Outlet)],
            WorkflowNodeKind.Wait => ["resumed", "expired"],
            WorkflowNodeKind.Approval => ["approved", "rejected", "expired"],
            WorkflowNodeKind.ForEach => ["each", "completed"],
            _ => []
        };

        static SemanticLifecycleExpectationKind? WorkflowExpectationKindFor(LifecycleExpectationSyntax expectation, LifecycleExpectationScope scope) => expectation.Expectation switch
        {
            LifecycleExpectationKind.Completes when scope.Nodes is not null => SemanticLifecycleExpectationKind.Completes,
            LifecycleExpectationKind.Fails when scope.ContainsNode(expectation.Target!) => SemanticLifecycleExpectationKind.Fails,
            LifecycleExpectationKind.Waits when scope.ContainsNode(expectation.Target!) => SemanticLifecycleExpectationKind.Waits,
            _ => null
        };

        SemanticLifecycleSpecification? BindLifecycleSpecification(
            LifecycleSpecificationSyntax specification,
            BoundReadModel subject,
            Dictionary<string, SemanticCommand> commands,
            (StateMachineSyntax? Machine, WorkflowSyntax? Workflow) owner)
        {
            var ownerName = owner.Machine?.Name ?? owner.Workflow!.Name;
            var failed = false;
            void Fail(string message, SourceLocation location)
            {
                failed = true;
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Specification '{specification.Name}' of '{ownerName}': {message}", location);
            }

            var subjectKey = subject.Model.Properties.FirstOrDefault(property => property.IsIdentifier)?.Type;
            var (given, givenFailed) = BindLifecycleGiven(specification.Given, commands, subjectKey);
            var appended = specification.WhenAppended is { } append ? BindSpecificationEvent(append, commands, subjectKey: subjectKey) : null;
            failed = givenFailed || (specification.WhenAppended is not null && appended is null);
            var started = BindLifecycleStart(specification.WhenStarted, owner.Workflow, subjectKey, Fail);
            CheckLifecycleTrigger(specification, owner, Fail);
            var nodes = owner.Workflow?.Nodes.ToDictionary(node => node.Name, StringComparer.Ordinal);
            var outcomes = BindLifecycleOutcomes(specification.Outcomes, nodes, Fail);
            var (then, thenFailed) = BindLifecycleExpectations(specification.Then, commands, new(owner.Machine, nodes), Fail);
            return failed || thenFailed ? null : new(specification.Name, given) { WhenAppended = appended, WhenStarted = started, Outcomes = outcomes, Then = then };
        }

        (ImmutableArray<SemanticSpecificationEvent> Events, bool Failed) BindLifecycleGiven(
            IEnumerable<SpecificationEventSyntax> steps,
            Dictionary<string, SemanticCommand> commands,
            SemanticTypeReference? subjectKey)
        {
            var given = ImmutableArray.CreateBuilder<SemanticSpecificationEvent>();
            var failed = false;
            foreach (var step in steps)
            {
                if (BindSpecificationEvent(step, commands, historicalFact: true, subjectKey: subjectKey) is { } bound) given.Add(bound);
                else failed = true;
            }

            return (given.ToImmutable(), failed);
        }

        SemanticValue? BindLifecycleStart(ExpressionSyntax? key, WorkflowSyntax? workflow, SemanticTypeReference? subjectKey, Action<string, SourceLocation> fail)
        {
            if (key is null) return null;
            if (workflow is null)
            {
                fail("'when start' belongs to a workflow specification.", key.Location);
                return null;
            }

            if (subjectKey is not null && BindConcreteValue(key, subjectKey, "workflow subject key", false) is { } value) return value;
            fail("'when start' needs a literal subject key of the read model's identifier type.", key.Location);
            return null;
        }

        (ImmutableArray<SemanticLifecycleExpectation> Expectations, bool Failed) BindLifecycleExpectations(
            IEnumerable<LifecycleExpectationSyntax> stated,
            Dictionary<string, SemanticCommand> commands,
            LifecycleExpectationScope scope,
            Action<string, SourceLocation> fail)
        {
            var expectations = ImmutableArray.CreateBuilder<SemanticLifecycleExpectation>();
            var failed = false;
            foreach (var expectation in stated)
            {
                if (BindLifecycleExpectation(expectation, commands, scope, fail) is { } bound) expectations.Add(bound);
                else failed = true;
            }

            return (expectations.ToImmutable(), failed);
        }

        SemanticLifecycleExpectation? BindLifecycleExpectation(
            LifecycleExpectationSyntax expectation,
            Dictionary<string, SemanticCommand> commands,
            LifecycleExpectationScope scope,
            Action<string, SourceLocation> fail)
        {
            if (expectation.Expectation == LifecycleExpectationKind.Sends) return BindInvocationExpectation(expectation, commands, fail);
            if (LifecycleExpectationKindFor(expectation, scope) is { } kind) return new(kind, expectation.Target);
            fail($"'{expectation.Expectation}' {expectation.Target} is not something a {(scope.Machine is not null ? "state machine" : "workflow")} specification can expect.", expectation.Location);
            return null;
        }

        SemanticLifecycleExpectationKind? LifecycleExpectationKindFor(LifecycleExpectationSyntax expectation, LifecycleExpectationScope scope) => expectation.Expectation switch
        {
            LifecycleExpectationKind.State when scope.Machine?.States.Any(state => state.Name == expectation.Target) == true => SemanticLifecycleExpectationKind.State,
            LifecycleExpectationKind.Starts when syntax.Workflows.Any(candidate => candidate.Name == expectation.Target) => SemanticLifecycleExpectationKind.Starts,
            _ => WorkflowExpectationKindFor(expectation, scope)
        };

        SemanticLifecycleExpectation? BindInvocationExpectation(LifecycleExpectationSyntax expectation, Dictionary<string, SemanticCommand> commands, Action<string, SourceLocation> fail)
        {
            if (!IsAbilityTarget(expectation.Target))
            {
                return CommandId(commands, expectation.Target!, expectation.Location) is { } command
                    ? new(SemanticLifecycleExpectationKind.Sends, expectation.Target) { Command = command }
                    : null;
            }

            if (FindAbility(expectation.Target!) is not null) return new(SemanticLifecycleExpectationKind.Invokes, expectation.Target);
            fail($"'{expectation.Target}' is not one declared ability.", expectation.Location);
            return null;
        }

        sealed record LifecycleExpectationScope(StateMachineSyntax? Machine, Dictionary<string, WorkflowNodeSyntax>? Nodes)
        {
            internal bool ContainsNode(string name) => Nodes?.ContainsKey(name) == true;
        }
    }
}
