// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Api;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Represents the verdict of one state machine or workflow specification.
/// </summary>
/// <param name="Owner">The name of the state machine or workflow the specification belongs to.</param>
/// <param name="Name">The specification name.</param>
/// <param name="Failures">What did not hold; empty when the specification passed.</param>
public sealed record SemanticLifecycleSpecificationResult(string Owner, string Name, ImmutableArray<string> Failures)
{
    /// <summary>
    /// Gets whether the specification passed.
    /// </summary>
    public bool Passed => Failures.IsEmpty;

    /// <summary>Gets the state-entry bodies reached by the specification that the reference evaluator did not execute.</summary>
    public ImmutableArray<string> Unevaluated { get; init; } = [];
}

/// <summary>
/// Runs the specifications of state machines and workflows in the reference evaluator.
/// </summary>
/// <remarks>
/// A state machine resolves its starting state from the followed read model after the first event it observes, falling back
/// to the initial state. It records entry into that state before evaluating transitions for that event. For each event it takes
/// the first declared transition whose guard holds over the followed read model after the event and whose target the current
/// state allows (the targets of the transitions declared under it).
/// A workflow run is stepped deterministically:
/// decisions are computed from the subject read model, actions send their command, and a wait or approval takes the outlet the
/// specification states with <c>outcome</c> or, with none, suspends the run. A state-entry body triggered by the appended fact
/// is reported as unevaluated, not as a failure.
/// </remarks>
public static class SemanticLifecycleRunner
{
    static readonly string[] _activationSuffixes = ["Lifecycle", "StateMachine"];

    enum RunEnd
    {
        NotStarted,
        Completed,
        Failed,
        Waiting
    }

    /// <summary>
    /// Runs every state machine and workflow specification of a model.
    /// </summary>
    /// <param name="model">The validated executable semantic model.</param>
    /// <returns>One result per specification.</returns>
    public static ImmutableArray<SemanticLifecycleSpecificationResult> RunAll(ExecutableSemanticModel model) => RunAll(model, null, CancellationToken.None);

    /// <summary>
    /// Runs every state machine and workflow specification of a model, running workflow compute bodies through the evaluator's body-execution provider when it has one.
    /// </summary>
    /// <param name="model">The validated executable semantic model.</param>
    /// <param name="evaluator">The evaluator that holds the provider and resolved bodies, or null to run without bodies.</param>
    /// <param name="cancellationToken">The run cancellation.</param>
    /// <returns>One result per specification.</returns>
    /// <remarks>
    /// With a provider, a compute node takes the outlet its body chooses; an <c>outcome</c> the specification states for the node must agree with it.
    /// A body the provider cannot run makes the specification unsupported-as-failure with the diagnostic. Without a provider the specification's <c>outcome</c>, or the single <c>next</c> outlet, is used.
    /// </remarks>
    public static ImmutableArray<SemanticLifecycleSpecificationResult> RunAll(ExecutableSemanticModel model, ISemanticEvaluator? evaluator, CancellationToken cancellationToken)
    {
        var results = ImmutableArray.CreateBuilder<SemanticLifecycleSpecificationResult>();
        var application = model.Application;
        if (application.StateMachines.All(machine => machine.Specifications.IsDefaultOrEmpty) && application.Workflows.All(workflow => workflow.Specifications.IsDefaultOrEmpty)) return [];
        var compilation = SemanticExecutionPlan.CompileForSpecifications(model);
        AppendStateMachineResults(application, compilation, results);
        AppendWorkflowResults(application, compilation, SemanticComputeBodyExecution.For(evaluator), results, cancellationToken);
        return results.ToImmutable();
    }

    /// <summary>
    /// Derives the current state of a state machine instance from the facts that happened to it.
    /// </summary>
    /// <param name="plan">The execution plan.</param>
    /// <param name="machine">The state machine.</param>
    /// <param name="facts">The facts in order.</param>
    /// <param name="key">The identity of the instance.</param>
    /// <returns>The current state and the effects of every state entered on the last fact, activation first.</returns>
    public static (string State, ImmutableArray<SemanticStateEntry> Effects) Derive(SemanticExecutionPlan plan, SemanticStateMachine machine, ImmutableArray<SemanticFact> facts, SemanticValue key)
    {
        var derived = DeriveState(plan, machine, facts, key);
        return (derived.State, derived.Effects);
    }

    static void AppendStateMachineResults(SemanticApplication application, SemanticExecutionPlanCompilation compilation, ImmutableArray<SemanticLifecycleSpecificationResult>.Builder results)
    {
        foreach (var machine in application.StateMachines)
        {
            foreach (var specification in machine.Specifications)
            {
                results.Add(compilation.Plan is null
                    ? new(machine.Name, specification.Name, ["The model cannot be planned for execution."])
                    : RunStateMachine(compilation.Plan, machine, specification));
            }
        }
    }

    static void AppendWorkflowResults(SemanticApplication application, SemanticExecutionPlanCompilation compilation, SemanticComputeBodyExecution computes, ImmutableArray<SemanticLifecycleSpecificationResult>.Builder results, CancellationToken cancellationToken)
    {
        foreach (var workflow in application.Workflows)
        {
            foreach (var specification in workflow.Specifications)
            {
                results.Add(compilation.Plan is null
                    ? new(workflow.Name, specification.Name, ["The model cannot be planned for execution."])
                    : new(workflow.Name, specification.Name, RunWorkflow(compilation.Plan, workflow, specification, computes, cancellationToken)));
            }
        }
    }

    static (string State, ImmutableArray<SemanticStateEntry> Effects, List<string> Problems, bool Activated, ImmutableArray<string> Entered) DeriveState(
        SemanticExecutionPlan plan, SemanticStateMachine machine, ImmutableArray<SemanticFact> facts, SemanticValue key)
    {
        var problems = new List<string>();
        var state = machine.States.Single(candidate => candidate.IsInitial);
        var stateMember = plan.ReadModels.TryGetValue(machine.ReadModel, out var readModel) ? ActivationMember(machine, readModel) : null;
        var observedEvents = ObservedEvents(plan, machine);
        var activated = false;
        var effects = ImmutableArray<SemanticStateEntry>.Empty;
        var entered = ImmutableArray<string>.Empty;
        for (var index = 0; index < facts.Length; index++)
        {
            effects = [];
            entered = [];
            var fact = facts[index];
            if (!SemanticValueRules.AreEqual(fact.Destination, key)) continue;
            var (values, problem) = ModelValues(plan, machine.ReadModel, facts[..(index + 1)], key);
            if (problem is not null) problems.Add(problem);

            // The reactor delivers projection and transition events. Only the first delivery activates the instance.
            if (!activated && Observes(observedEvents, fact))
            {
                state = ResolveActivationState(machine, stateMember, values, state);
                activated = true;
                effects = state.Entering;
                entered = [state.Name];
            }
            var transition = FindTransition(machine, state.Name, fact, values);
            if (transition is null) continue;
            state = machine.States.Single(candidate => candidate.Name == transition.To);
            effects = effects.AddRange(state.Entering);
            entered = entered.Add(state.Name);
        }

        return (state.Name, effects, problems, activated, entered);
    }

    static SemanticProperty? ActivationMember(SemanticStateMachine machine, SemanticReadModel model)
    {
        var suffix = _activationSuffixes.FirstOrDefault(candidate => machine.Name.Length > candidate.Length && machine.Name.EndsWith(candidate, StringComparison.Ordinal));
        var prefix = suffix is null ? machine.Name : machine.Name[..^suffix.Length];
        string[] names = ["State", "Status", "CurrentState", "CurrentStatus", $"{prefix}State", $"{prefix}Status"];
        var candidates = model.Properties.Where(property =>
            property.Type is { Kind: SemanticTypeReferenceKind.Primitive, Primitive: SemanticPrimitiveType.Text, IsOptional: false, IsCollection: false } &&
            names.Contains(property.Name, StringComparer.OrdinalIgnoreCase)).Take(2).ToArray();
        return candidates.Length == 1 ? candidates[0] : null;
    }

    static HashSet<SemanticId?> ObservedEvents(SemanticExecutionPlan plan, SemanticStateMachine machine) =>
        plan.Projections.Values.Where(projection => projection.Target == SemanticProjectionTargetKind.ReadModel && projection.ReadModel == machine.ReadModel)
            .SelectMany(projection => projection.GetAffectedInstances()).Select(affected => affected.EventContract)
            .Concat(machine.Transitions.Select(transition => (SemanticId?)transition.Event)).ToHashSet();

    static bool Observes(HashSet<SemanticId?> events, SemanticFact fact) => events.Contains(null) || events.Contains(fact.EventContract);

    static SemanticState ResolveActivationState(SemanticStateMachine machine, SemanticProperty? member, Dictionary<SemanticId, SemanticValue>? values, SemanticState initial)
    {
        if (member is null || values?.GetValueOrDefault(member.Id) is not SemanticTextValue text) return initial;

        // Match the generated reactor's invariant-uppercase lookup in declaration order.
        return machine.States.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, text.Value, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ApiNames.Pascal(candidate.Name), text.Value, StringComparison.OrdinalIgnoreCase)) ?? initial;
    }

    static SemanticStateTransition? FindTransition(SemanticStateMachine machine, string state, SemanticFact fact, Dictionary<SemanticId, SemanticValue>? values)
    {
        var allowed = machine.Transitions.Where(transition => transition.From == state).Select(transition => transition.To).ToHashSet(StringComparer.Ordinal);
        return machine.Transitions.Where(transition => transition.Event == fact.EventContract)
            .FirstOrDefault(transition => allowed.Contains(transition.To) && GuardMatches(transition, values));
    }

    static bool GuardMatches(SemanticStateTransition transition, Dictionary<SemanticId, SemanticValue>? values)
    {
        if (transition.Guard is null) return true;
        return values is not null && SemanticConditionEvaluator.Evaluate(transition.Guard, values);
    }

    static SemanticLifecycleSpecificationResult RunStateMachine(SemanticExecutionPlan plan, SemanticStateMachine machine, SemanticLifecycleSpecification specification)
    {
        var failures = ImmutableArray.CreateBuilder<string>();
        if (specification.WhenAppended is null) return new(machine.Name, specification.Name, ["A state machine specification appends an event."]);
        var facts = Facts(plan, specification, out var rejection);
        if (rejection is not null) return new(machine.Name, specification.Name, [rejection]);
        var key = facts[^1].Destination;
        var (state, effects, problems, _, _) = DeriveState(plan, machine, facts, key);
        failures.AddRange(problems.Distinct());
        foreach (var expectation in specification.Then.Where(expectation => expectation.Kind == SemanticLifecycleExpectationKind.State))
        {
            if (state != expectation.Target) failures.Add($"Expected state '{expectation.Target}', but '{machine.Name}' is in '{state}'.");
        }

        string[] expectedSends = [.. specification.Then.Where(expectation => expectation.Kind == SemanticLifecycleExpectationKind.Sends).Select(expectation => CommandName(plan, expectation.Command))];
        string[] actualSends = [.. effects.Where(effect => effect.Kind == SemanticStateEntryKind.SendCommand).Select(effect => CommandName(plan, effect.Command))];
        Compare(failures, "invokes", expectedSends, actualSends);
        string[] expectedStarts = [.. specification.Then.Where(expectation => expectation.Kind == SemanticLifecycleExpectationKind.Starts).Select(expectation => expectation.Target!)];
        string[] actualStarts = [.. effects.Where(effect => effect.Kind == SemanticStateEntryKind.StartWorkflow).Select(effect => effect.Workflow!)];
        Compare(failures, "starts", expectedStarts, actualStarts);
        Compare(failures, "ability invocations", ExpectedAbilities(specification), [.. effects.Where(effect => effect.Kind == SemanticStateEntryKind.InvokeAbility).Select(effect => AbilityName(plan, effect.System, effect.Ability!))]);
        return new(machine.Name, specification.Name, failures.ToImmutable())
        {
            Unevaluated =
            [
                .. effects.Where(effect => effect.Kind == SemanticStateEntryKind.RunBody)
                    .Select(effect => UnevaluatedStateBody(machine, effect))
            ]
        };
    }

    static string UnevaluatedStateBody(SemanticStateMachine machine, SemanticStateEntry effect)
    {
        var state = machine.States.First(candidate => candidate.Entering.Contains(effect));
        return $"State '{state.Name}' of '{machine.Name}' runs entering body {effect.RequirementId}, which the reference evaluator does not evaluate.";
    }

    static ImmutableArray<string> RunWorkflow(SemanticExecutionPlan plan, SemanticWorkflow workflow, SemanticLifecycleSpecification specification, SemanticComputeBodyExecution computes, CancellationToken cancellationToken)
    {
        var failures = ImmutableArray.CreateBuilder<string>();
        var facts = Facts(plan, specification, out var rejection);
        if (rejection is not null) return [rejection];
        var key = specification.WhenAppended is not null ? facts[^1].Destination : specification.WhenStarted ?? SemanticValue.Null;
        var trigger = FindTrigger(plan, workflow, specification, facts);
        var (values, problem) = ModelValues(plan, workflow.Subject, facts, key);
        var triggerFact = trigger?.TriggerKind == SemanticWorkflowTriggerKind.Event && !facts.IsEmpty ? facts[^1] : null;
        var triggerEvent = triggerFact is null ? null : plan.Events[triggerFact.EventContract];
        var triggerValues = triggerFact is null ? null : new SemanticCompositeValue(triggerFact.Values);
        var run = new Run(workflow, specification, values) { Computes = computes, CancellationToken = cancellationToken, Key = facts.IsEmpty ? null : key, TriggerValues = triggerValues, TriggerEvent = triggerEvent };
        if (problem is not null) failures.Add(problem);
        if (trigger is not null) run.Walk(trigger.Name);
        else run.Started = false;
        failures.AddRange(run.Problems);
        foreach (var expectation in specification.Then)
        {
            var failure = WorkflowExpectationFailure(run, expectation);
            if (failure is not null) failures.Add(failure);
        }

        string[] expectedSends = [.. specification.Then.Where(expectation => expectation.Kind == SemanticLifecycleExpectationKind.Sends).Select(expectation => CommandName(plan, expectation.Command))];
        Compare(failures, "invokes", expectedSends, [.. run.Sent.Select(command => CommandName(plan, command))]);
        Compare(failures, "ability invocations", ExpectedAbilities(specification), [.. run.Invoked.Select(call => AbilityName(plan, call.System, call.Ability))]);
        return failures.ToImmutable();
    }

    static SemanticWorkflowNode? FindTrigger(SemanticExecutionPlan plan, SemanticWorkflow workflow, SemanticLifecycleSpecification specification, ImmutableArray<SemanticFact> facts)
    {
        if (specification.WhenAppended is null)
        {
            return workflow.Nodes.FirstOrDefault(node => node.Kind == SemanticWorkflowNodeKind.Trigger && node.TriggerKind is SemanticWorkflowTriggerKind.Manual or SemanticWorkflowTriggerKind.Schedule);
        }

        return workflow.Nodes.Where(node => node.Kind == SemanticWorkflowNodeKind.Trigger).FirstOrDefault(node => node.TriggerKind switch
        {
            SemanticWorkflowTriggerKind.Event => node.Event == facts[^1].EventContract,
            SemanticWorkflowTriggerKind.StateEntered => StateEntered(plan, workflow, node, facts),
            _ => false
        });
    }

    static string? WorkflowExpectationFailure(Run run, SemanticLifecycleExpectation expectation) => expectation.Kind switch
    {
        SemanticLifecycleExpectationKind.Completes when run.End != RunEnd.Completed => $"Expected the run to complete, but {run.Describe()}.",
        SemanticLifecycleExpectationKind.Fails when run.End != RunEnd.Failed || run.Node != expectation.Target => $"Expected the run to fail at '{expectation.Target}', but {run.Describe()}.",
        SemanticLifecycleExpectationKind.Waits when run.End != RunEnd.Waiting || run.Node != expectation.Target => $"Expected the run to wait at '{expectation.Target}', but {run.Describe()}.",
        _ => null
    };

    static bool StateEntered(SemanticExecutionPlan plan, SemanticWorkflow workflow, SemanticWorkflowNode node, ImmutableArray<SemanticFact> after)
    {
        var machine = plan.Model.Application.StateMachines.FirstOrDefault(candidate => candidate.Name == node.StateMachine);
        if (machine is null || machine.ReadModel != workflow.Subject) return false;
        var key = after[^1].Destination;
        var current = DeriveState(plan, machine, after, key);
        if (!current.Entered.Contains(node.State!)) return false;
        var previous = DeriveState(plan, machine, after[..^1], key);
        return !previous.Activated || previous.State != node.State;
    }

    static string[] ExpectedAbilities(SemanticLifecycleSpecification specification) =>
        [.. specification.Then.Where(expectation => expectation.Kind == SemanticLifecycleExpectationKind.Invokes).Select(expectation => expectation.Target!)];

    static string AbilityName(SemanticExecutionPlan plan, SemanticId system, string ability) =>
        $"{plan.Model.Application.Systems.FirstOrDefault(candidate => candidate.Id == system)?.Name ?? system.ToString()}.{ability}";

    static string CommandName(SemanticExecutionPlan plan, SemanticId command) => plan.Commands.TryGetValue(command, out var declared) ? declared.Name : command.ToString();

    static void Compare(ImmutableArray<string>.Builder failures, string what, string[] expected, string[] actual)
    {
        if (!expected.SequenceEqual(actual, StringComparer.Ordinal)) failures.Add($"Expected {what} [{string.Join(", ", expected)}], but got [{string.Join(", ", actual)}].");
    }

    static ImmutableArray<SemanticFact> Facts(SemanticExecutionPlan plan, SemanticLifecycleSpecification specification, out string? rejection)
    {
        rejection = null;
        try
        {
            return [.. specification.Given.Concat(specification.WhenAppended is null ? [] : [specification.WhenAppended])
                .Select(value => new SemanticFact(value.EventContract, value.EventSource?.Value ?? SemanticValue.Null, value.Values)
                {
                    Context = value.EventSource is null ? null : new(value.EventSource),
                    Route = plan.FormatFixtureRoute(value.Route)
                })
                .Select(fact => SemanticCaptureEvaluation.TakeEventSourceKey(plan, fact))];
        }
        catch (InvalidSemanticContract exception)
        {
            rejection = exception.Message;
            return [];
        }
    }

    // The followed read model as it is after the facts, keyed by property identity; null when the facts build no instance of it.
    static (Dictionary<SemanticId, SemanticValue>? Values, string? Problem) ModelValues(SemanticExecutionPlan plan, SemanticId readModel, ImmutableArray<SemanticFact> facts, SemanticValue key)
    {
        if (facts.IsEmpty) return (null, null);
        var established = new SemanticEvaluator().EstablishSpecificationWorld(plan, facts, default);
        if (established is not SemanticAccepted accepted)
        {
            return (null, established switch
            {
                SemanticUnsupported unsupported => $"The facts cannot be projected: {unsupported.Details}",
                SemanticRejected rejected => $"The facts are rejected: {rejected.Details}",
                _ => "The facts cannot be projected."
            });
        }
        var instances = accepted.World.ReadModels.Where(instance => instance.ReadModel == readModel).ToArray();
        var instance = instances.FirstOrDefault(candidate => SemanticValueRules.AreEqual(candidate.Key, key));
        return (instance?.Values.ToDictionary(value => value.TargetProperty, value => value.Value), null);
    }

    sealed class Run(SemanticWorkflow workflow, SemanticLifecycleSpecification specification, Dictionary<SemanticId, SemanticValue>? subject)
    {
        readonly Dictionary<string, SemanticWorkflowNode> _nodes = workflow.Nodes.ToDictionary(node => node.Name, StringComparer.Ordinal);
        readonly Dictionary<string, int> _arrivals = new(StringComparer.Ordinal);
        readonly List<string> _pendingJoins = [];
        readonly Dictionary<string, ImmutableArray<SemanticAbilityFieldValue>> _earlier = new(StringComparer.Ordinal);
        readonly HashSet<string> _completedJoins = new(StringComparer.Ordinal);
        int _iterations = 1;

        public List<SemanticId> Sent { get; } = [];

        public SemanticComputeBodyExecution Computes { get; init; } = SemanticComputeBodyExecution.None;

        public CancellationToken CancellationToken { get; init; }

        public SemanticValue? Key { get; init; }

        public SemanticCompositeValue? TriggerValues { get; init; }

        public SemanticEventContract? TriggerEvent { get; init; }

        public List<string> Problems { get; } = [];

        public List<(SemanticId System, string Ability)> Invoked { get; } = [];

        public RunEnd End { get; private set; } = RunEnd.NotStarted;

        public string? Node { get; private set; }

        public bool Started { get; set; } = true;

        public string Describe() => !Started ? "no run started" : End switch
        {
            RunEnd.Completed => "the run completed",
            RunEnd.Failed => $"the run failed at '{Node}'",
            RunEnd.Waiting => $"the run waits at '{Node}'",
            _ => "the run did not end"
        };

        public void Walk(string start)
        {
            if (!Step(start)) return;

            // A branch ending at a join does not complete the run until every reached join is satisfied.
            if (_pendingJoins.Count > 0) Suspend(_pendingJoins[0]);
            else End = RunEnd.Completed;
        }

        static bool IsFailureOutlet(string? outlet) =>
            string.Equals(outlet, "failed", StringComparison.Ordinal) || string.Equals(outlet, "refused", StringComparison.Ordinal) || string.Equals(outlet, "rejected", StringComparison.Ordinal) || string.Equals(outlet, "expired", StringComparison.Ordinal);

        // Returns true while the run is still going.
        bool Step(string name)
        {
            var guard = 0;
            while (guard++ < 10_000)
            {
                var node = _nodes[name];
                var resolution = ResolveOutlet(node);
                if (resolution.BranchResult is { } branchResult) return branchResult;
                var continuation = FollowEdge(node, resolution.Outlet);
                if (continuation.BranchResult is { } terminalResult) return terminalResult;
                name = continuation.Next!;
            }

            End = RunEnd.Failed;
            Node = name;
            return false;
        }

        // A null branch result follows an edge; a value ends this branch without changing global completion.
        (string? Outlet, bool? BranchResult) ResolveOutlet(SemanticWorkflowNode node) => node.Kind switch
        {
            SemanticWorkflowNodeKind.Trigger => ("next", null),
            SemanticWorkflowNodeKind.Decision => (subject is not null && SemanticConditionEvaluator.Evaluate(node.Condition!, subject) ? node.WhenTrue : node.WhenFalse, null),
            SemanticWorkflowNodeKind.ForEach => FanOut(node) ? ("completed", null) : (null, false),
            _ => ResolveActivityOutlet(node)
        };

        (string? Outlet, bool? BranchResult) ResolveActivityOutlet(SemanticWorkflowNode node)
        {
            switch (node.Kind)
            {
                case SemanticWorkflowNodeKind.Action:
                    return (Act(node), null);
                case SemanticWorkflowNodeKind.Compute:
                    return ResolveCompute(node);
                case SemanticWorkflowNodeKind.Wait when node.Duration is not null:
                    return ("resumed", null);
                case SemanticWorkflowNodeKind.Wait or SemanticWorkflowNodeKind.Approval:
                    return ResolveOutcome(node);
                default:
                    var outlet = Join(node, out var ends);
                    return (outlet, ends ? true : null);
            }
        }

        string? ComputeDefault(SemanticWorkflowNode node) =>
            workflow.Edges.Any(edge => edge.From == node.Name && edge.Outlet == "next") ? "next" : null;

        (string? Outlet, bool? BranchResult) ResolveCompute(SemanticWorkflowNode node)
        {
            if (!Computes.HasProvider) return ResolveOutcome(node);
            var context = new SemanticComputeContext(
                workflow.Name,
                node.Name,
                subject is null ? null : new SemanticCompositeValue([.. subject.Select(entry => new SemanticPropertyValue(entry.Key, entry.Value))]),
                Key,
                TriggerValues,
                _earlier.ToImmutableDictionary(StringComparer.Ordinal),
                null,
                null)
            {
                TriggerEvent = TriggerEvent?.Id,
                TriggerEventRevision = TriggerEvent?.Revision
            };
            var result = Computes.Compute(workflow, node, context, CancellationToken);
            if (result.Diagnostic is not null)
            {
                Problems.Add($"The compute body of '{node.Name}' cannot run: {result.Diagnostic}");
                End = RunEnd.Failed;
                Node = node.Name;
                return (null, false);
            }

            _earlier[node.Name] = result.Returned;
            var stated = specification.Outcomes.FirstOrDefault(outcome => outcome.Node == node.Name)?.Outlet;
            if (stated is not null && stated != result.Outlet) Problems.Add($"The specification expects '{node.Name}' to take '{stated}', but its body took '{result.Outlet}'.");
            return (result.Outlet, null);
        }

        (string? Outlet, bool? BranchResult) ResolveOutcome(SemanticWorkflowNode node)
        {
            var outlet = specification.Outcomes.FirstOrDefault(outcome => outcome.Node == node.Name)?.Outlet;
            if (outlet is null && node.Kind == SemanticWorkflowNodeKind.Compute) outlet = ComputeDefault(node);
            if (outlet is not null) return (outlet, null);
            Suspend(node.Name);
            return (null, false);
        }

        (string? Next, bool? BranchResult) FollowEdge(SemanticWorkflowNode node, string? outlet)
        {
            var edge = workflow.Edges.FirstOrDefault(candidate => candidate.From == node.Name && candidate.Outlet == outlet);
            if (edge is not null) return (edge.To, null);
            if (!IsFailureOutlet(outlet)) return (null, true);
            End = RunEnd.Failed;
            Node = node.Name;
            return (null, false);
        }

        string Act(SemanticWorkflowNode node)
        {
            var outlet = specification.Outcomes.FirstOrDefault(outcome => outcome.Node == node.Name)?.Outlet ?? "next";
            var attempts = outlet == "failed" ? node.MaxAttempts ?? 1 : 1;
            for (var attempt = 0; attempt < attempts; attempt++)
            {
                if (node.Ability is not null) Invoked.Add((node.System, node.Ability));
                else Sent.Add(node.Command);
            }

            return outlet;
        }

        void Suspend(string node)
        {
            End = RunEnd.Waiting;
            Node = node;
        }

        bool FanOut(SemanticWorkflowNode node)
        {
            var items = subject is not null && subject.TryGetValue(node.Items, out var value) && value is SemanticArrayValue array ? array.Values.Length : 0;
            var each = workflow.Edges.FirstOrDefault(edge => edge.From == node.Name && edge.Outlet == "each");
            var outer = _iterations;
            _iterations = Math.Max(1, items);
            if (each is not null)
            {
                for (var item = 0; item < items; item++)
                {
                    if (!Step(each.To)) return false;
                }
            }

            _iterations = outer;
            return true;
        }

        // A join reached in a branch counts as an arrival and ends that branch; once its mode is satisfied it continues.
        string? Join(SemanticWorkflowNode node, out bool ends)
        {
            ends = true;
            if (_completedJoins.Contains(node.Name)) return "next";
            var arrivals = _arrivals[node.Name] = _arrivals.GetValueOrDefault(node.Name) + 1;
            if (arrivals < JoinThreshold(node))
            {
                RecordPendingJoin(node.Name);
                return "next";
            }

            _pendingJoins.Remove(node.Name);
            _completedJoins.Add(node.Name);
            ends = false;
            return "next";
        }

        int JoinThreshold(SemanticWorkflowNode node) => node.JoinMode switch
        {
            SemanticJoinMode.Any => 1,
            SemanticJoinMode.AtLeast => node.JoinCount!.Value,
            _ => Math.Max(1, workflow.Edges.Count(edge => edge.To == node.Name)) * _iterations
        };

        void RecordPendingJoin(string name)
        {
            if (!_pendingJoins.Contains(name, StringComparer.Ordinal)) _pendingJoins.Add(name);
        }
    }
}
