// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static readonly string[] _decisionReserved = ["next", "failed", "refused", "resumed", "expired", "approved", "rejected", "each", "completed"];

    private sealed partial class ValidationContext
    {
        static bool KnownState(SemanticWorkflowNode node, ImmutableArray<SemanticStateMachine> machines) =>
            node.StateMachine is not null && node.State is not null &&
            machines.FirstOrDefault(machine => machine.Name == node.StateMachine)?.States.Any(state => state.Name == node.State) == true;

        static bool HasRetryPolicyError(SemanticWorkflowNode node) =>
            node.MaxAttempts is < 1 || node.AttemptTimeout is < 1 || node.RetryDelay is < 1;

        static bool ValidDecisionOutlets(SemanticWorkflowNode node) =>
            AuthorNamedOutlet(node.WhenTrue) && AuthorNamedOutlet(node.WhenFalse) && node.WhenTrue != node.WhenFalse;

        static bool AuthorNamedOutlet(string? outlet) => outlet is not null && !_decisionReserved.Contains(outlet);

        static void ValidateApprovalNode(SemanticWorkflowNode node, string where)
        {
            if (node.Approver is null || node.ApproverKind is null || node.ExpiresAfter is < 1) throw new InvalidSemanticContract($"The approval {where} must name who approves.");
        }

        static void ValidateForEachNode(SemanticWorkflowNode node, string where, Dictionary<SemanticId, SemanticProperty> subject)
        {
            if (!subject.TryGetValue(node.Items, out var items) || !items.Type.IsCollection || node.MaxParallel is < 1) throw new InvalidSemanticContract($"The foreach {where} must iterate a collection property of the subject.");
        }

        static void ValidateJoinNode(SemanticWorkflowNode node, string where)
        {
            if (node.JoinMode is null || node.JoinMode == SemanticJoinMode.AtLeast != (node.JoinCount is > 0)) throw new InvalidSemanticContract($"The join {where} is malformed.");
        }

        static bool HasConflictingWaitOptions(SemanticWorkflowNode node) =>
            node.Duration is not null && (node.ExpiresAfter is not null || node.Event.IsSet);

        void ValidateWorkflowNode(SemanticWorkflowNode node, string where, WorkflowNodeScope scope)
        {
            switch (node.Kind)
            {
                case SemanticWorkflowNodeKind.Trigger:
                    ValidateTriggerNode(node, where, scope.StateMachines);
                    break;
                case SemanticWorkflowNodeKind.Compute:
                    ValidateComputeNode(where);
                    break;
                case SemanticWorkflowNodeKind.Action:
                    ValidateActionNode(node, where, scope);
                    break;
                case SemanticWorkflowNodeKind.Decision:
                    ValidateDecisionNode(node, where, scope.Subject);
                    break;
                case SemanticWorkflowNodeKind.Wait:
                    ValidateWaitNode(node, where);
                    break;
                case SemanticWorkflowNodeKind.Approval:
                    ValidateApprovalNode(node, where);
                    break;
                case SemanticWorkflowNodeKind.ForEach:
                    ValidateForEachNode(node, where, scope.Subject);
                    break;
                case SemanticWorkflowNodeKind.Join:
                    ValidateJoinNode(node, where);
                    break;
                default:
                    throw new InvalidSemanticContract($"The {where} has an unknown kind.");
            }
        }

        void ValidateTriggerNode(SemanticWorkflowNode node, string where, ImmutableArray<SemanticStateMachine> machines)
        {
            var valid = node.TriggerKind switch
            {
                SemanticWorkflowTriggerKind.Event => _events.ContainsKey(node.Event),
                SemanticWorkflowTriggerKind.StateEntered => KnownState(node, machines),
                SemanticWorkflowTriggerKind.Schedule => node.Every is > 0 || node.At is not null,
                SemanticWorkflowTriggerKind.Manual => true,
                _ => false
            };
            if (!valid) throw new InvalidSemanticContract($"The trigger {where} is malformed or names something unknown.");
        }

        void ValidateComputeNode(string where)
        {
            if (!_semanticVersion.IsAtLeast(SemanticVersion.V51)) throw new InvalidSemanticContract($"Compute nodes require ESM v51 or later ({where}).");
        }

        void ValidateActionNode(SemanticWorkflowNode node, string where, WorkflowNodeScope scope)
        {
            if (node.Ability is not null)
            {
                ValidateLifecycleAbilityCall(where, node.System, node.Ability, node.Inputs, scope.Subject, scope.Results);
                if (HasRetryPolicyError(node) || node.ExpiresAfter is < 1) throw new InvalidSemanticContract($"The action {where} has a non-positive attempt, timeout, retry delay or expiry.");
                return;
            }

            if (!_commands.ContainsKey(node.Command)) throw new InvalidSemanticContract($"The action {where} sends an unknown command.");
            if (HasRetryPolicyError(node)) throw new InvalidSemanticContract($"The action {where} has a non-positive attempt policy.");
        }

        void ValidateDecisionNode(SemanticWorkflowNode node, string where, Dictionary<SemanticId, SemanticProperty> subject)
        {
            if (node.Condition is null || !ValidDecisionOutlets(node))
            {
                throw new InvalidSemanticContract($"The decision {where} must hold a condition and two distinct author-named outlets.");
            }

            ValidateCondition(node.Condition, subject);
        }

        void ValidateWaitNode(SemanticWorkflowNode node, string where)
        {
            if ((node.Duration is null) == !_events.ContainsKey(node.Event) || node.Duration is < 1 || node.ExpiresAfter is < 1 || HasConflictingWaitOptions(node))
            {
                throw new InvalidSemanticContract($"The wait {where} must wait for exactly one of an event and a duration.");
            }
        }

        private sealed record WorkflowNodeScope(
            ImmutableArray<SemanticStateMachine> StateMachines,
            Dictionary<SemanticId, SemanticProperty> Subject,
            Dictionary<string, ImmutableArray<SemanticAbilityField>> Results);
    }
}
