// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Performs the action of an ESM v6 specification - a command, an append, the clock, a trigger or a capture record -
/// and runs the reactions it sets off until they settle.
/// </summary>
/// <remarks>
/// <c>given clock</c> fixes when the scenario happens: every command, append and reaction in it occurs at that instant,
/// except what a clock occurrence sets off, which occurs at the instant it fell due. An explicit
/// <c>given identity</c> independently supplies the audit identity of the command or append.
/// </remarks>
internal static class SemanticScenario
{
    /// <summary>
    /// Gets the audit identity a specification attributes the facts it gives to; a real caller identity is a runtime matter.
    /// </summary>
    internal static SemanticCausedBy SpecificationIdentity { get; } = new("specification", "specification", "specification");

    /// <summary>
    /// Performs the specification's action.
    /// </summary>
    /// <param name="evaluator">The evaluator commands run through.</param>
    /// <param name="plan">The capability-admitted plan.</param>
    /// <param name="world">The established world.</param>
    /// <param name="expected">The specification.</param>
    /// <param name="queries">The queries to answer once the reactions settle.</param>
    /// <param name="actionFacts">How many of the resulting facts the action itself appended, ahead of those reactions appended.</param>
    /// <param name="invocations">Every invocation the reactions made, in invocation order.</param>
    /// <returns>The accepted scenario with every new fact, or what rejected it or is unsupported.</returns>
    public static SemanticExecutionResult Perform(
        ISemanticEvaluator evaluator,
        SemanticExecutionPlan plan,
        SemanticWorld world,
        SemanticSpecification expected,
        ImmutableArray<SemanticQueryRequest> queries,
        out int actionFacts,
        out ImmutableArray<SemanticRecordedInvocation> invocations)
    {
        var loop = new SemanticReactionLoop(evaluator, plan, world)
        {
            GivenTimeZone = expected.GivenTimeZone,
            AbilityAnswers = expected.GivenAbilityAnswers.IsDefault ? [] : expected.GivenAbilityAnswers,
            ActionIdentity = expected.GivenIdentity is { } givenIdentity ? new(givenIdentity.Subject, givenIdentity.Name, givenIdentity.UserName) : null
        };
        var result = Perform(plan, evaluator, loop, world, expected, queries, out actionFacts);
        invocations = loop.Invocations;
        return result;
    }

    internal static DateTimeOffset GivenInstant(string value) => Instant(value);

    internal static SemanticExecutionRequest CommandRequest(
        SemanticExecutionPlan plan,
        SemanticSpecificationCommand when,
        ImmutableArray<SemanticQueryRequest> queries)
    {
        // Command execution expects a complete request; the specification itself retains only authored values.
        var supplied = when.Values.Select(value => value.TargetProperty).ToHashSet();
        var omitted = plan.Commands[when.Command].Properties
            .Where(property => property.Type.IsOptional && !property.IsGenerated && !supplied.Contains(property.Id))
            .Select(property => new SemanticPropertyValue(property.Id, SemanticValue.Null));
        return SemanticExecutionRequest.Create(when.Command, when.Values.AddRange(omitted), queries) with
        {
            AllocatedIdentities = when.EventSource is null
                ? ImmutableDictionary.Create<SemanticId, SemanticValue>()
                : ImmutableDictionary<SemanticId, SemanticValue>.Empty.Add(when.Command, when.EventSource.Value),
            AllocatedEventSourceType = when.EventSource?.Type,
            GeneratedValues = when.GeneratedValues
        };
    }

    static SemanticExecutionResult Perform(
        SemanticExecutionPlan plan,
        ISemanticEvaluator evaluator,
        SemanticReactionLoop loop,
        SemanticWorld world,
        SemanticSpecification expected,
        ImmutableArray<SemanticQueryRequest> queries,
        out int actionFacts)
    {
        actionFacts = 0;
        DateTimeOffset? clock = expected.GivenClock is { } given ? Instant(given) : null;
        var occurrence = SemanticCommandOccurrence.FromFixture(clock);

        loop.Pin(expected.GivenGenerated);
        SemanticExecutionResult? failure;
        SemanticExecutionResponse? response = null;
        try
        {
            var recordCapture = expected.GivenCaptures.Select(given => plan.Captures[given.Capture]).FirstOrDefault(capture => capture.EventsSource is not null);
            if (recordCapture is not null)
            {
                return new SemanticUnsupported(loop.World, SemanticExecutionCapability.Specification, $"Capture '{recordCapture.Name}' consumes public events; present given events rather than capture records.");
            }
            if (loop.FoldCaptures() is { } historyFailure) return historyFailure;
            switch (expected)
            {
                case { When: { } when }:
                    var executed = evaluator.Execute(plan, world, CommandRequest(plan, when, []) with { Caller = expected.GivenCaller, Occurrence = occurrence, AuditIdentity = loop.ActionIdentity, ContextTimeZone = expected.GivenTimeZone, ContextTimeZones = SemanticCalendar.Given(plan, expected.GivenTimeZone), ScenarioTimeZone = expected.GivenTimeZone });
                    if (executed is not SemanticAccepted accepted)
                    {
                        return executed;
                    }

                    response = accepted.Response;
                    actionFacts = accepted.Facts.Length;
                    failure = loop.AcceptCommand(accepted, clock, isAction: true);
                    break;
                case { WhenAppended: { } appended }:
                    actionFacts = 1;
                    failure = loop.Append(
                        SemanticCaptureEvaluation.TakeEventSourceKey(plan, new SemanticFact(appended.EventContract, appended.EventSource?.Value ?? SemanticValue.Null, appended.Values)
                        {
                            Context = appended.EventSource is null ? null : new(appended.EventSource),
                            Tags = plan.Events[appended.EventContract].Tags,
                            Occurred = clock,
                            CausedBy = loop.ActionIdentity,
                            Route = plan.FormatFixtureRoute(appended.Route)
                        }),
                        clock,
                        isAction: true);
                    break;
                default:
                    failure = PerformAutomaticAction(plan, loop, expected, clock);
                    break;
            }
            failure ??= loop.Settle();
        }
        catch (InvalidSemanticContract exception)
        {
            return SemanticExecutionFailure.From(exception).Rejected(loop.World);
        }

        if (failure is not null)
        {
            return failure;
        }

        var zone = expected.GivenTimeZone;
        var calendarContext = new SemanticCalendarContext(clock, null, zone, zone, SemanticCalendar.Given(plan, zone));
        var execution = SemanticEvaluator.ExecuteQueries(plan, loop.World, loop.World, loop.Facts, queries, expected.GivenCaller, SemanticReducerBodyExecution.For(evaluator), SemanticPolicyBodyExecution.For(evaluator), calendarContext: calendarContext, cancellationToken: SemanticReducerBodyExecution.TokenFor(evaluator));
        return execution is SemanticAccepted acceptedScenario ? acceptedScenario with { Response = response } : execution;
    }

    static SemanticExecutionResult? PerformAutomaticAction(
        SemanticExecutionPlan plan,
        SemanticReactionLoop loop,
        SemanticSpecification expected,
        DateTimeOffset? clock)
    {
        switch (expected)
        {
            case { WhenRedelivered: { } redelivered }:
                var reaction = plan.Reactions.Single(reaction => reaction.Id == redelivered.Reaction);
                var givenFact = loop.World.Facts[redelivered.Given];
                return loop.Redeliver(reaction, givenFact, clock);
            case { WhenClock: { } advance }:
                return Advance(plan, loop, clock!.Value, Instant(advance));
            case { WhenTrigger: { } fired }:
                return Fire(plan, loop, fired, clock);
            case { WhenCapture: { } presented }:
                var occurrence = SemanticCommandOccurrence.FromFixture(clock);
                return Present(plan, loop, expected, presented, occurrence);
            default:
                return null;
        }
    }

    static SemanticExecutionResult? Advance(SemanticExecutionPlan plan, SemanticReactionLoop loop, DateTimeOffset from, DateTimeOffset to)
    {
        if (!SemanticClock.TryFindDue([.. plan.RunningReactions], from, to, out var due))
        {
            return new SemanticUnsupported(loop.World, SemanticExecutionCapability.Reaction, $"Advancing the clock makes more than {SemanticClock.MaximumOccurrences} occurrences due.");
        }

        foreach (var (at, reaction, trigger) in due)
        {
            if ((loop.Fire(reaction, trigger, ImmutableDictionary<SemanticId, SemanticValue>.Empty, SemanticExpressionRootKind.Trigger, null, at) ?? loop.Settle()) is { } failure)
            {
                return failure;
            }
        }

        return null;
    }

    static SemanticExecutionResult? Fire(SemanticExecutionPlan plan, SemanticReactionLoop loop, SemanticSpecificationTrigger fired, DateTimeOffset? clock)
    {
        var values = fired.Values.ToDictionary(value => value.TargetProperty, value => value.Value);
        foreach (var reaction in plan.RunningReactions)
        {
            foreach (var trigger in reaction.Triggers.Where(trigger => trigger.Kind == fired.Kind && trigger.Source == fired.Trigger))
            {
                if ((loop.Fire(reaction, trigger, values, SemanticExpressionRootKind.Trigger, null, clock) ?? loop.Settle()) is { } failure)
                {
                    return failure;
                }
            }
        }

        return null;
    }

    static SemanticExecutionResult? Present(
        SemanticExecutionPlan plan,
        SemanticReactionLoop loop,
        SemanticSpecification expected,
        SemanticSpecificationCapture presented,
        SemanticCommandOccurrence? occurrence)
    {
        var capture = plan.Captures[presented.Capture];
        if (capture.EventsSource is not null)
        {
            // A source-events capture consumes published facts, not records presented from an outside system; the reference
            // evaluator can observe the facts but has no record shape to present, so it declines rather than guessing.
            return new SemanticUnsupported(
                loop.World,
                SemanticExecutionCapability.Specification,
                $"Capture '{capture.Name}' consumes public events; the reference evaluator does not present records to a source-events capture.");
        }

        var key = KeyOf(presented.Record, capture.Key);
        var previous = expected.GivenCaptures.LastOrDefault(given => given.Capture == presented.Capture &&
            SemanticValueRules.AreEqual(KeyOf(given.Record, capture.Key), key))?.Record;
        var evaluated = SemanticCaptureEvaluation.Evaluate(
            plan,
            capture,
            previous,
            presented.Record,
            occurrence,
            fact => loop.Append(fact, occurrence?.Occurred) ?? loop.Settle());
        if (evaluated.Unsupported is { } reason)
        {
            return new SemanticUnsupported(loop.World, SemanticExecutionCapability.Specification, reason);
        }

        return evaluated.Failure;
    }

    static SemanticValue KeyOf(SemanticCaptureRecord record, string key) =>
        record.Fields.SingleOrDefault(field => field.Name == key && field.Kind == SemanticCaptureFieldKind.Value)?.Value
        ?? throw new InvalidSemanticContract($"A capture record has no scalar key '{key}'.");

    static DateTimeOffset Instant(string value) =>
        DateTimeOffset.ParseExact(value, "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
