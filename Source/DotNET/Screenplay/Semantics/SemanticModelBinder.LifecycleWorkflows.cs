// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static long Seconds(WorkflowDurationSyntax duration) => duration.Amount * duration.Unit switch
        {
            IntervalUnit.Seconds => 1L,
            IntervalUnit.Minutes => 60L,
            IntervalUnit.Hours => 3_600L,
            _ => 86_400L
        };

        static long? OptionalSeconds(WorkflowDurationSyntax? duration) => duration is null ? null : Seconds(duration);

        static SemanticWorkflowNode? BindWorkflowSchedule(SemanticWorkflowNode trigger, TriggerSourceSyntax? source) => source switch
        {
            IntervalTriggerSourceSyntax interval => trigger with
            {
                TriggerKind = SemanticWorkflowTriggerKind.Schedule,
                Every = Seconds(new(interval.Amount, interval.Unit, interval.Location))
            },
            ScheduleTriggerSourceSyntax schedule => trigger with
            {
                TriggerKind = SemanticWorkflowTriggerKind.Schedule,
                At = (int)schedule.Time.ToTimeSpan().TotalSeconds,
                OnDayOfWeek = schedule.DayOfWeek is { } day ? (int)day : null,
                OnDayOfMonth = schedule.DayOfMonth
            },
            _ => null
        };

        static SemanticWorkflowNode BindWorkflowJoin(WorkflowNodeSyntax node) =>
            new(node.Name, SemanticWorkflowNodeKind.Join)
            {
                JoinMode = node.JoinMode switch { WorkflowJoinMode.Any => SemanticJoinMode.Any, WorkflowJoinMode.AtLeast => SemanticJoinMode.AtLeast, _ => SemanticJoinMode.All },
                JoinCount = node.JoinCount
            };

        SemanticWorkflow? BindWorkflow(WorkflowSyntax workflow, Dictionary<string, SemanticCommand> commands)
        {
            var before = _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            if (SubjectOf(workflow.Subject, workflow.Location) is not { } subject) return null;
            var nodes = new List<SemanticWorkflowNode>();
            var edges = new List<SemanticWorkflowEdge>();
            var binding = new WorkflowBinding(workflow, subject, WorkflowNodeResults(workflow));
            foreach (var node in workflow.Nodes)
            {
                if (BindWorkflowNode(node, binding, commands) is { } bound)
                {
                    var id = Resolve(SemanticAddress.ForWorkflowNode(_applicationIdentity, workflow.Name, node.Name), node.Location);
                    nodes.Add(bound with { Id = id });
                }

                edges.AddRange(node.Edges.Where(edge => edge.Target.Length > 0).Select(edge => new SemanticWorkflowEdge(node.Name, edge.Outlet, edge.Target)));
            }

            var specifications = workflow.Specifications.Select(specification => BindLifecycleSpecification(specification, subject, commands, (null, workflow))).OfType<SemanticLifecycleSpecification>().ToImmutableArray();
            return _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) > before ? null : new(workflow.Name, subject.Model.Id, [.. nodes], [.. edges])
            {
                Id = Resolve(SemanticAddress.ForWorkflow(_applicationIdentity, workflow.Name), workflow.Location),
                Specifications = specifications
            };
        }

        SemanticWorkflowNode? BindWorkflowNode(WorkflowNodeSyntax node, WorkflowBinding workflow, Dictionary<string, SemanticCommand> commands) => node.NodeKind switch
        {
            WorkflowNodeKind.Trigger => BindWorkflowTrigger(node),
            WorkflowNodeKind.Action => BindWorkflowAction(node, workflow, commands),
            WorkflowNodeKind.Compute => BindWorkflowCompute(node, workflow),
            _ => BindWorkflowControlNode(node, workflow)
        };

        SemanticWorkflowNode? BindWorkflowControlNode(WorkflowNodeSyntax node, WorkflowBinding workflow) => node.NodeKind switch
        {
            WorkflowNodeKind.Decide => BindWorkflowDecision(node, workflow),
            WorkflowNodeKind.Wait => BindWorkflowWait(node),
            WorkflowNodeKind.Approval => BindWorkflowApproval(node),
            WorkflowNodeKind.ForEach => BindWorkflowForEach(node, workflow.Subject),
            _ => BindWorkflowJoin(node)
        };

        SemanticWorkflowNode? BindWorkflowTrigger(WorkflowNodeSyntax node)
        {
            var trigger = new SemanticWorkflowNode(node.Name, SemanticWorkflowNodeKind.Trigger);
            return node.TriggerKind switch
            {
                WorkflowTriggerKind.Event => EventId(node.Event!, node.Location) is { } @event ? trigger with { TriggerKind = SemanticWorkflowTriggerKind.Event, Event = @event } : null,
                WorkflowTriggerKind.StateEntered => trigger with { TriggerKind = SemanticWorkflowTriggerKind.StateEntered, StateMachine = node.StateMachine, State = node.State },
                WorkflowTriggerKind.Schedule => BindWorkflowSchedule(trigger, node.Schedule),
                _ => trigger with { TriggerKind = SemanticWorkflowTriggerKind.Manual }
            };
        }

        SemanticWorkflowNode? BindWorkflowAction(WorkflowNodeSyntax node, WorkflowBinding workflow, Dictionary<string, SemanticCommand> commands)
        {
            if (IsAbilityTarget(node.Command)) return BindWorkflowAbility(node, workflow);
            return CommandId(commands, node.Command!, node.Location) is { } command
                ? new(node.Name, SemanticWorkflowNodeKind.Action)
                {
                    Command = command,
                    MaxAttempts = node.Attempts,
                    AttemptTimeout = OptionalSeconds(node.Timeout),
                    RetryDelay = OptionalSeconds(node.RetryAfter)
                }
                : null;
        }

        SemanticWorkflowNode? BindWorkflowAbility(WorkflowNodeSyntax node, WorkflowBinding workflow) =>
            BindLifecycleAbility($"Workflow action '{node.Name}'", node.Command!, node.Mappings, node.Location, workflow.Subject.Properties, workflow.Results) is { } call
                ? new(node.Name, SemanticWorkflowNodeKind.Action)
                {
                    System = call.System,
                    Ability = call.Ability,
                    Inputs = call.Inputs,
                    MaxAttempts = node.Attempts,
                    AttemptTimeout = OptionalSeconds(node.Timeout),
                    RetryDelay = OptionalSeconds(node.RetryAfter),
                    ExpiresAfter = OptionalSeconds(node.ExpiresAfter)
                }
                : null;

        SemanticWorkflowNode BindWorkflowCompute(WorkflowNodeSyntax node, WorkflowBinding workflow) =>
            new(node.Name, SemanticWorkflowNodeKind.Compute)
            {
                Returns = workflow.Results.GetValueOrDefault(node.Name, []),
                RequirementId = RequireLifecycleBody(SemanticImplementationRole.WorkflowCompute, workflow.Subject.Address, $"{workflow.Syntax.Name}/{node.Name}", node.File, node.Code)
            };

        SemanticWorkflowNode? BindWorkflowDecision(WorkflowNodeSyntax node, WorkflowBinding workflow)
        {
            if (ReadsNodeResult(node, workflow.Syntax)) return null;
            var edges = node.Edges.ToArray();
            if (edges.Length != 2)
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Decide '{node.Name}' needs exactly two outlets.", node.Location);
                return null;
            }

            return BindCondition(node.Condition!, workflow.Subject.Properties) is { } condition
                ? new(node.Name, SemanticWorkflowNodeKind.Decision) { Condition = condition, WhenTrue = edges[0].Outlet, WhenFalse = edges[1].Outlet }
                : null;
        }

        SemanticWorkflowNode? BindWorkflowWait(WorkflowNodeSyntax node)
        {
            if (node.Duration is { } duration) return new(node.Name, SemanticWorkflowNodeKind.Wait) { Duration = Seconds(duration) };
            return EventId(node.Event!, node.Location) is { } waited
                ? new(node.Name, SemanticWorkflowNodeKind.Wait) { Event = waited, ExpiresAfter = OptionalSeconds(node.ExpiresAfter) }
                : null;
        }

        SemanticWorkflowNode? BindWorkflowApproval(WorkflowNodeSyntax node)
        {
            if (WorkflowApproverKind(node.By) is not { } kind)
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Approver '{node.By}' is neither a persona nor a policy.", node.Location);
                return null;
            }

            return new(node.Name, SemanticWorkflowNodeKind.Approval) { ApproverKind = kind, Approver = node.By, ExpiresAfter = OptionalSeconds(node.ExpiresAfter) };
        }

        SemanticApproverKind? WorkflowApproverKind(string? approver)
        {
            if ((syntax.Personas ?? []).Any(persona => persona.Name == approver)) return SemanticApproverKind.Persona;
            return syntax.Policies.Any(policy => policy.Name == approver) ? SemanticApproverKind.Policy : null;
        }

        SemanticWorkflowNode? BindWorkflowForEach(WorkflowNodeSyntax node, BoundReadModel subject)
        {
            if (!subject.Properties.TryGetValue(node.Items!, out var items) || !items.Type.IsCollection)
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Foreach '{node.Name}' must iterate a collection property of '{subject.Syntax.Name}'.", node.Location);
                return null;
            }

            return new(node.Name, SemanticWorkflowNodeKind.ForEach) { Items = items.Id, MaxParallel = node.Parallel };
        }

        sealed record WorkflowBinding(WorkflowSyntax Syntax, BoundReadModel Subject, Dictionary<string, ImmutableArray<SemanticAbilityField>> Results);
    }
}
