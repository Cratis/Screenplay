// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Runs executable semantic specifications through the reference evaluator.
/// </summary>
public interface ISemanticSpecificationRunner
{
    /// <summary>
    /// Executes and compares one specification from the plan.
    /// </summary>
    /// <param name="plan">The capability-admitted plan.</param>
    /// <param name="specification">The specification semantic identity.</param>
    /// <returns>The normalized execution and deterministic comparison failures.</returns>
    SemanticSpecificationRun Run(SemanticExecutionPlan plan, SemanticId specification);

    /// <summary>Runs a specification with cancellation for host-owned rules.</summary>
    /// <param name="plan">The admitted plan.</param>
    /// <param name="specification">The specification identity.</param>
    /// <param name="cancellationToken">Host cancellation.</param>
    /// <returns>The normalized run.</returns>
    SemanticSpecificationRun RunWithCancellation(SemanticExecutionPlan plan, SemanticId specification, CancellationToken cancellationToken) => Run(plan, specification);
}

/// <summary>
/// Represents one normalized reference execution of a semantic specification.
/// </summary>
/// <param name="Specification">The specification semantic identity.</param>
/// <param name="Passed">Whether every authored expectation matched.</param>
/// <param name="Execution">The normalized command execution result.</param>
/// <param name="Failures">Expectation failures in deterministic comparison order.</param>
public sealed record SemanticSpecificationRun(
    SemanticId Specification,
    bool Passed,
    SemanticExecutionResult Execution,
    ImmutableArray<string> Failures)
{
    /// <summary>
    /// Gets every invocation the specification's slice's reactions made, in invocation order, whether or not the command
    /// accepted it and whether or not the slice owns the command.
    /// </summary>
    public ImmutableArray<SemanticRecordedInvocation> Invocations { get; init; } = [];
}

/// <summary>
/// Executes semantic specifications against immutable in-memory world state.
/// </summary>
/// <remarks>
/// Unlike public world establishment, given events without a source retain their legacy null destination,
/// and events observed by a reducer do not make a specification unsupported unless it asserts or queries
/// that reducer's read-model state.
/// </remarks>
/// <param name="evaluator">The reference semantic evaluator.</param>
public sealed class SemanticSpecificationRunner(ISemanticEvaluator evaluator) : ISemanticSpecificationRunner
{
    readonly ISemanticBodyExecutionProviderFactory? _providerFactory;
    readonly IEnumerable<SemanticImplementationBody> _bodies = [];

    /// <summary>Initializes a runner with one host-owned provider per specification run.</summary>
    /// <param name="factory">The provider factory.</param>
    /// <param name="bodies">Resolved implementation bodies.</param>
    public SemanticSpecificationRunner(ISemanticBodyExecutionProviderFactory factory, IEnumerable<SemanticImplementationBody> bodies)
        : this(new SemanticEvaluator())
    {
        _providerFactory = factory;
        _bodies = [.. bodies];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SemanticSpecificationRunner"/> class with the reference evaluator.
    /// </summary>
    public SemanticSpecificationRunner()
        : this(new SemanticEvaluator())
    {
    }

    /// <summary>Runs a compilation without host cancellation.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="specification">The specification identity.</param>
    /// <returns>The normalized run.</returns>
    public SemanticSpecificationRun Run(SemanticCompilation compilation, SemanticId specification) => RunWithCancellation(compilation, specification, default);

    /// <summary>
    /// Executes a source-bound specification and enriches failures with its effective fixture values and origins.
    /// </summary>
    /// <param name="compilation">The validated source compilation owning both the ESM and its provenance sidecar.</param>
    /// <param name="specification">The specification semantic identity.</param>
    /// <param name="cancellationToken">Cancellation for host-owned rule execution.</param>
    /// <returns>The reference execution, or a failed unsupported result when plan admission fails.</returns>
    public SemanticSpecificationRun RunWithCancellation(SemanticCompilation compilation, SemanticId specification, CancellationToken cancellationToken)
    {
        var admitted = SemanticExecutionPlan.CompileForSpecifications(compilation.Model);
        if (admitted.Plan is not { } plan)
        {
            var details = string.Join("; ", admitted.Issues.Select(issue => issue.Details));
            var unsupported = new SemanticUnsupported(SemanticWorld.Empty, SemanticExecutionCapability.Specification, details);
            return new(specification, false, unsupported, [details]);
        }

        return EnrichFailures(compilation, RunWithCancellation(plan, specification, cancellationToken));
    }

    /// <inheritdoc/>
    public SemanticSpecificationRun Run(SemanticExecutionPlan plan, SemanticId specification) => RunWithCancellation(plan, specification, default);

    /// <inheritdoc/>
    public SemanticSpecificationRun RunWithCancellation(SemanticExecutionPlan plan, SemanticId specification, CancellationToken cancellationToken)
    {
        if (_providerFactory is null) return WithCancellation(cancellationToken).RunCore(plan, specification);
        using var run = new SemanticBodyExecutionRun(_providerFactory, plan.Model.Application, _bodies, cancellationToken);
        return new SemanticSpecificationRunner(run.Evaluator).WithCancellation(cancellationToken).RunCore(plan, specification);
    }

    internal static SemanticSpecificationRun EnrichFailures(SemanticCompilation compilation, SemanticSpecificationRun run, bool includeFixtureValues = true)
    {
        if (run.Passed || !compilation.SpecificationOrigins.TryGetValue(run.Specification, out var origin) ||
            (origin.Case is null && !origin.Steps.Any(step => step.Example is not null || step.Values.Any(value => value.Origin == Syntax.Specifications.SpecificationValueOrigin.Case))))
        {
            return run;
        }

        var prefix = origin.Case is { } row ? $"Case '{row.Name}' of '{origin.Authored.Name}': " : string.Empty;
        if (!includeFixtureValues)
        {
            return AddProvenance(run, prefix, DescribeExamples(origin));
        }

        var fixtures = origin.Steps.SelectMany(step => step.Values.Select(value =>
            $"{step.Role}{(step.Example is null ? string.Empty : $" {step.Example.Name}")}: {value.Property} = {ScreenplaySyntaxText.Expression(value.Value)} ({value.Origin.ToString().ToLowerInvariant()}{(value.OverriddenValue is null ? string.Empty : $", replaces {ScreenplaySyntaxText.Expression(value.OverriddenValue)}")})"));
        var provenance = $"Effective fixtures: {string.Join("; ", fixtures)}.";
        return AddProvenance(run, prefix, $" {provenance}");
    }

    internal SemanticSpecificationRun RunCore(SemanticExecutionPlan plan, SemanticId specification, SemanticSpecificationDifferences? differences = null)
    {
        if (!plan.Specifications.TryGetValue(specification, out var expected))
        {
            var unsupported = new SemanticUnsupported(
                SemanticWorld.Empty,
                SemanticExecutionCapability.Specification,
                $"Specification '{specification}' is not in the execution plan.");
            return new(specification, false, unsupported, [unsupported.Details]);
        }

        // A specification is about the slice it belongs to and nothing else: other slices' reactions, captures and publications do not run.
        if (plan.IsolatedSlice is null && plan.SliceOf(specification) is { } slice)
        {
            plan = plan.IsolatedTo(slice);
        }

        var reducer = UnexecutableReducer(plan, expected, SemanticReducerBodyExecution.For(evaluator));
        if (reducer is not null)
        {
            var unsupported = new SemanticUnsupported(
                SemanticWorld.Empty,
                SemanticExecutionCapability.Projection,
                $"Reducer '{reducer.Name}' has opaque transitions and requires a target provider to compute read-model state.");
            return new(specification, false, unsupported, [unsupported.Details]);
        }

        var readModels = expected.GivenReadModels.Select(state => state.ReadModel)
            .Concat(expected.ThenReadModels.Select(state => state.ReadModel))
            .Concat(expected.ThenAbsentReadModels.Select(state => state.ReadModel))
            .Concat(expected.ThenQueries.Where(query => plan.Queries.ContainsKey(query.Query)).Select(query => plan.Queries[query.Query].ReadModel));
        if (readModels.Any(plan.IsUnadmittedReadModel))
        {
            var unsupported = new SemanticUnsupported(
                SemanticWorld.Empty,
                SemanticExecutionCapability.Projection,
                "Specification requires read-model state whose projection was not admitted by scoped execution-plan compilation.");
            return new(specification, false, unsupported, [unsupported.Details]);
        }

        var establishment = EstablishWorld(plan, expected, out var world, evaluator);
        if (establishment is not SemanticAccepted)
        {
            var details = establishment switch
            {
                SemanticUnsupported unsupported => unsupported.Details,
                SemanticRejected rejected => rejected.Details,
                _ => "World establishment did not complete."
            };
            return new(specification, false, establishment, [details]);
        }

        var queries = expected.ThenQueries.Select(value => new SemanticQueryRequest(value.Query, value.Key) { Filters = value.Filters }).ToImmutableArray();

        // Since ESM v6 an action sets reactions off, and a specification can act through the clock, a trigger or a capture.
        var acts = HasAction(expected);
        if (plan.Model.SemanticVersion.IsAtLeast(SemanticVersion.V6) && acts)
        {
            var performed = SemanticScenario.Perform(evaluator, plan, world, expected, queries, out var actionFacts, out var invocations);
            var compared = Compare(plan, expected, performed, differences, actionFacts, invocations);
            return new(specification, compared.IsEmpty, performed, compared) { Invocations = invocations };
        }

        var request = expected.When is null
            ? SemanticExecutionRequest.ForQueries(queries)
            : SemanticExecutionRequest.Create(expected.When.Command, expected.When.Values, queries) with
            {
                AllocatedIdentities = expected.When.EventSource is null
                    ? ImmutableDictionary.Create<SemanticId, SemanticValue>()
                    : ImmutableDictionary<SemanticId, SemanticValue>.Empty.Add(expected.When.Command, expected.When.EventSource.Value),
                AllocatedEventSourceType = expected.When.EventSource?.Type,
                GeneratedValues = expected.When.GeneratedValues
            };

        // An append is an occurrence, not a command: enforce append constraints, project, then query.
        // Models before ESM v6 have no reactions to run.
        var execution = expected.WhenAppended is { } appended
            ? SemanticEvaluator.Append(
                plan,
                world,
                new SemanticFact(
                appended.EventContract,
                appended.EventSource?.Value ?? SemanticValue.Null,
                appended.Values)
                {
                    Context = appended.EventSource is null ? null : new(appended.EventSource),
                    Route = plan.FormatFixtureRoute(appended.Route)
                },
                queries,
                expected.GivenCaller,
                SemanticReducerBodyExecution.For(evaluator),
                SemanticReducerBodyExecution.TokenFor(evaluator),
                SemanticPolicyBodyExecution.For(evaluator))
            : evaluator.Execute(plan, world, WithQueryFixtures(plan, expected, request));
        var failures = Compare(plan, expected, execution, differences);
        return new(specification, failures.IsEmpty, execution, failures);
    }

    internal SemanticSpecificationRunner WithCancellation(CancellationToken cancellationToken) =>
        cancellationToken.CanBeCanceled ? new(new SemanticCancellationEvaluator(evaluator, cancellationToken)) : this;

    static SemanticSpecificationRun AddProvenance(SemanticSpecificationRun run, string prefix, string suffix) =>
        run with { Failures = [.. run.Failures.Select(failure => $"{prefix}{failure}{suffix}")] };

    static string DescribeExamples(EffectiveSpecification origin)
    {
        var examples = origin.Steps.Select(step => step.Example?.Name).OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
        return examples.Length == 0 ? string.Empty : $" Examples: {string.Join(", ", examples)}.";
    }

    static SemanticExecutionRequest WithQueryFixtures(SemanticExecutionPlan plan, SemanticSpecification expected, SemanticExecutionRequest request)
    {
        request = request with { Caller = expected.GivenCaller };
        if (expected.GivenClock is not { } given)
        {
            return request;
        }

        var instant = SemanticScenario.GivenInstant(given);
        var queries = request.Queries.Select(query => plan.Queries.GetValueOrDefault(query.Query) is { } contract && (contract.Tones is not null || contract.Where is not null)
            ? query with { QueryClock = instant }
            : query).ToImmutableArray();
        var zone = queries.Any(query => query.QueryClock is not null) ? expected.GivenTimeZone : null;
        return request with { Queries = queries, ScenarioTimeZone = zone, ContextTimeZone = zone, ContextTimeZones = SemanticCalendar.Given(plan, zone) };
    }

    static SemanticRejected? GivenFacts(SemanticExecutionPlan plan, SemanticSpecification specification, out ImmutableArray<SemanticFact> facts)
    {
        try
        {
            facts = [.. specification.GivenEvents
                .Select(value => new SemanticFact(value.EventContract, value.EventSource?.Value ?? SemanticValue.Null, value.Values)
                {
                    Context = value.EventSource is null ? null : new(value.EventSource),

                    // Facts given before the scenario happened at its clock, by the specification's audit identity, so a projection that reads occurred or causedBy can run over them.
                    Occurred = specification.GivenClock is { } clock ? SemanticScenario.GivenInstant(clock) : null,
                    CausedBy = specification.GivenClock is null ? null : SemanticScenario.SpecificationIdentity,
                    Route = plan.FormatFixtureRoute(value.Route)
                })
                .Select(fact => SemanticCaptureEvaluation.TakeEventSourceKey(plan, fact))];
            return null;
        }
        catch (InvalidSemanticContract exception)
        {
            facts = [];
            return SemanticExecutionFailure.From(exception).Rejected(SemanticWorld.Empty);
        }
    }

    static SemanticReducer? UnexecutableReducer(SemanticExecutionPlan plan, SemanticSpecification expected, SemanticReducerBodyExecution execution) =>
        SemanticEvaluator.AllReducers(plan).FirstOrDefault(candidate => !execution.CanExecute(plan, candidate) &&
            (AssertsReducerState(plan, expected, candidate) || MatchesReducerHistory(plan, expected, candidate)));

    static bool AssertsReducerState(SemanticExecutionPlan plan, SemanticSpecification expected, SemanticReducer candidate) =>
        candidate.From is null && (expected.GivenReadModels.Any(state => state.ReadModel == candidate.ReadModel) ||
            expected.ThenReadModels.Any(state => state.ReadModel == candidate.ReadModel) ||
            expected.ThenAbsentReadModels.Any(state => state.ReadModel == candidate.ReadModel) ||
            expected.ThenQueries.Any(query => plan.Queries.TryGetValue(query.Query, out var target) && target.ReadModel == candidate.ReadModel));

    static bool MatchesReducerHistory(SemanticExecutionPlan plan, SemanticSpecification expected, SemanticReducer candidate) =>
        candidate.From is { } filter && candidate.Transitions.Any(transition => expected.GivenEvents.Any(fact =>
            fact.EventContract == transition.EventContract && filter.Matches(plan.Model.Application, plan.FormatFixtureRoute(fact.Route))));

    static SemanticExecutionResult EstablishWorld(
        SemanticExecutionPlan plan,
        SemanticSpecification specification,
        out SemanticWorld world,
        ISemanticEvaluator evaluator)
    {
        if (GivenFacts(plan, specification, out var facts) is { } rejected)
        {
            world = SemanticWorld.Empty;
            return rejected;
        }

        var establishment = SemanticReducerBodyExecution.EstablishSpecificationWorld(evaluator, plan, facts);
        if (establishment is not SemanticAccepted accepted)
        {
            world = SemanticWorld.Empty;
            return establishment;
        }

        var readModels = accepted.World.ReadModels.ToList();
        foreach (var state in specification.GivenReadModels)
        {
            var existing = readModels.SingleOrDefault(value =>
                value.ReadModel == state.ReadModel && SemanticValueRules.AreEqual(value.Key, state.Key));
            if (existing is not null)
            {
                readModels.Remove(existing);
            }

            readModels.Add(new(state.ReadModel, state.Key, state.Values));
        }

        try
        {
            world = accepted.World.WithProjectionState([.. readModels], accepted.World.PendingChildren);
            return accepted;
        }
        catch (InvalidSemanticContract exception)
        {
            world = SemanticWorld.Empty;
            return SemanticExecutionFailure.From(exception).Rejected(world);
        }
    }

    // actionFacts is how many leading facts the action itself appended, in ESM v6; before v6 it is -1 and every fact is the action's.
    static ImmutableArray<string> Compare(
        SemanticExecutionPlan plan,
        SemanticSpecification expected,
        SemanticExecutionResult execution,
        SemanticSpecificationDifferences? differences,
        int actionFacts = -1,
        ImmutableArray<SemanticRecordedInvocation> invocations = default)
    {
        var failures = ImmutableArray.CreateBuilder<string>();
        if (expected.ThenDenied)
        {
            if (execution is not SemanticRejected { Category: SemanticRejectionCategory.Unauthorized })
            {
                failures.Add($"Expected Unauthorized, got {execution.Kind}{(execution is SemanticRejected rejected ? $" ({rejected.Category})" : string.Empty)}.");
            }

            return failures.ToImmutable();
        }

        if (expected.ThenErrors.Length > 0)
        {
            CompareRejection(expected, execution, failures, differences is not null);
            return failures.ToImmutable();
        }

        if (execution is not SemanticAccepted accepted)
        {
            failures.Add($"Expected Accepted, got {execution.Kind}.{(execution is SemanticRejected rejected ? $" {rejected.Details}" : string.Empty)}");
            return failures.ToImmutable();
        }

        CompareFollowingFacts(plan, expected, accepted.Facts, actionFacts, failures, differences);
        if (!expected.ThenInvocations.IsDefaultOrEmpty)
        {
            SemanticInvocationComparison.Compare(plan, expected.ThenInvocations, invocations.IsDefault ? [] : invocations, expected.ThenEventsInAnyOrder, failures);
        }

        var commandFacts = actionFacts >= 0 ? accepted.Facts[..actionFacts] : accepted.Facts;
        var generatedIdentifier = expected.When is { } when && plan.Commands[when.Command].Properties.Any(property => property.IsIdentifier && property.IsGenerated);
        if (!generatedIdentifier && expected.When?.EventSource is { } commandSource && commandFacts.Any(fact => !SemanticValueRules.AreEqual(fact.Destination, commandSource.Value)))
        {
            failures.Add("Produced fact destination does not match the specification command event source.");
        }
        CompareReadModels(expected.ThenReadModels, accepted.World.ReadModels, failures, "read model", differences);
        foreach (var absent in expected.ThenAbsentReadModels)
        {
            if (accepted.World.ReadModels.Any(instance => instance.ReadModel == absent.ReadModel &&
                SemanticValueRules.AreEqual(instance.Key, absent.Key)))
            {
                failures.Add(DescribePresentRow(absent, differences));
            }
        }
        CompareQueries(plan, expected.ThenQueries, accepted.Queries, failures, differences);
        CompareResponse(expected.ThenReturns, accepted.Response, expected.When is { } action ? plan.Commands[action.Command].Response : null, failures, differences);
        return failures.ToImmutable();
    }

    static bool HasAction(SemanticSpecification specification) =>
        new object?[] { specification.When, specification.WhenAppended, specification.WhenClock, specification.WhenTrigger, specification.WhenCapture, specification.WhenRedelivered }
            .Any(action => action is not null);

    static string DescribePresentRow(SemanticSpecificationAbsentReadModel absent, SemanticSpecificationDifferences? differences) =>
        differences?.AbsentState(absent) ?? $"Expected read model '{absent.ReadModel}' with key '{absent.Key}' to be absent.";

    static void CompareFollowingFacts(
        SemanticExecutionPlan plan,
        SemanticSpecification expected,
        ImmutableArray<SemanticFact> facts,
        int actionFacts,
        ImmutableArray<string>.Builder failures,
        SemanticSpecificationDifferences? differences)
    {
        // In ESM v6 the appended event is the action itself, like a command's input: 'then' events are what followed it.
        var following = actionFacts >= 0 && expected.WhenAppended is not null ? facts[actionFacts..] : facts;
        if (ShouldCompareFacts(expected))
        {
            CompareFacts(plan, expected.ThenEvents, following, failures, expected.ThenEventsInAnyOrder, differences);
        }
    }

    static bool ShouldCompareFacts(SemanticSpecification specification) =>
        specification.ThenNoEvents || specification.WhenAppended is null || specification.ThenEvents.Length > 0;

    static void CompareResponse(
        SemanticSpecificationResponse? expected,
        SemanticExecutionResponse? actual,
        SemanticCommandResponse? contract,
        ImmutableArray<string>.Builder failures,
        SemanticSpecificationDifferences? differences)
    {
        switch (expected)
        {
            case null:
                return;
            case SemanticScalarSpecificationResponse scalar:
                if (actual is not SemanticScalarExecutionResponse response || !SemanticValueRules.AreEqual(scalar.Value, response.Value))
                {
                    failures.Add(differences?.ScalarResponse(scalar, actual, contract as SemanticScalarCommandResponse) ?? "Scalar response does not match the expected value.");
                }

                break;
            case SemanticRecordSpecificationResponse record:
                if (actual is not SemanticRecordExecutionResponse returned)
                {
                    failures.Add("Expected a record response.");
                    if (differences is not null && contract is SemanticRecordCommandResponse recordContract)
                    {
                        foreach (var assertion in record.Fields)
                        {
                            var field = recordContract.Fields.Single(field => field.Name == assertion.Name);
                            failures.Add(differences.ResponseField(field, assertion.Value, null));
                        }
                    }

                    break;
                }

                var assertions = record.Fields.ToDictionary(field => field.Name, StringComparer.Ordinal);
                var fields = returned.Fields.ToDictionary(field => field.Name, StringComparer.Ordinal);
                foreach (var field in ((SemanticRecordCommandResponse)contract!).Fields)
                {
                    if (assertions.TryGetValue(field.Name, out var assertion) &&
                        (!fields.TryGetValue(field.Name, out var value) || !SemanticValueRules.AreEqual(assertion.Value, value.Value)))
                    {
                        failures.Add(differences?.ResponseField(field, assertion.Value, value?.Value) ?? $"Response field '{field.Name}' does not match the expected value.");
                    }
                }

                break;
            default:
                throw new InvalidSemanticContract("A specification response variant is unsupported.");
        }
    }

    static void CompareRejection(
        SemanticSpecification expected,
        SemanticExecutionResult execution,
        ImmutableArray<string>.Builder failures,
        bool nameError)
    {
        var error = expected.ThenErrors.Single();
        var code = nameError && error.Code is { } expectedCode ? $" with code '{expectedCode}'" : string.Empty;
        if (execution is not SemanticRejected rejected || rejected.Category == SemanticRejectionCategory.Unauthorized)
        {
            failures.Add($"Expected Rejected{code}, got {execution.Kind}.");
            return;
        }

        if (SemanticModelValidator.IsQueryRejection(expected) && rejected.Category != SemanticRejectionCategory.Validation)
        {
            failures.Add($"Expected Validation rejection{code}, got {rejected.Category}.");
            return;
        }

        if (error.Code is not null && error.Code != rejected.Code)
        {
            failures.Add($"Expected rejection code '{error.Code}', got '{rejected.Code}'.");
        }

        if (error.Message is not null &&
            (error.Message != rejected.Details ||
             error.Message.StartsWith("$strings.", StringComparison.Ordinal) != rejected.MessageIsStringKey))
        {
            failures.Add($"Expected rejection message '{error.Message}', got '{rejected.Details}' (string key: {rejected.MessageIsStringKey}).");
        }
    }

    static void CompareFacts(
        SemanticExecutionPlan plan,
        ImmutableArray<SemanticSpecificationEvent> expected,
        ImmutableArray<SemanticFact> actual,
        ImmutableArray<string>.Builder failures,
        bool inAnyOrder,
        SemanticSpecificationDifferences? differences)
    {
        if (expected.Length != actual.Length)
        {
            failures.Add($"Expected {expected.Length} fact(s), got {actual.Length}.");
            if (differences is not null)
            {
                if (!expected.IsEmpty)
                {
                    failures.Add($"Expected facts: {string.Join(", ", expected.Select(fact => plan.Events[fact.EventContract].Name))}.");
                }

                failures.Add($"Actual facts: {string.Join(", ", actual.Select(fact => plan.Events[fact.EventContract].Name).DefaultIfEmpty("none"))}.");
            }
            return;
        }

        var routes = expected.Select(value => plan.FormatFixtureRoute(value.Route)).ToArray();
        if (inAnyOrder && plan.Model.SemanticVersion.IsAtLeast(SemanticVersion.V8))
        {
            // Augmenting paths reassign earlier wildcard matches instead of consuming an exact match greedily.
            var assignments = Enumerable.Repeat(-1, actual.Length).ToArray();
            var unmatched = new List<int>();
            for (var index = 0; index < expected.Length; index++)
            {
                if (!Assign(index, new bool[actual.Length])) unmatched.Add(index);
            }

            foreach (var index in unmatched)
            {
                // Only compare values when there is one unambiguous candidate left over.
                failures.Add(differences?.Fact(expected[index], UniqueCandidate(expected[index], actual.Where((_, slot) => assignments[slot] < 0)), index) ?? FactMismatch(index));
            }

            return;

            bool Assign(int expectation, bool[] visited)
            {
                for (var fact = 0; fact < actual.Length; fact++)
                {
                    if (visited[fact] || !FactMatches(expected[expectation], actual[fact], routes[expectation])) continue;
                    visited[fact] = true;
                    if (assignments[fact] < 0 || Assign(assignments[fact], visited))
                    {
                        assignments[fact] = expectation;
                        return true;
                    }
                }

                return false;
            }
        }

        var remaining = actual.ToList();
        for (var index = 0; index < expected.Length; index++)
        {
            var matched = inAnyOrder ? remaining.FindIndex(fact => FactMatches(expected[index], fact, routes[index])) : index;
            if (matched < 0 || !FactMatches(expected[index], inAnyOrder ? remaining[matched] : actual[index], routes[index]))
            {
                failures.Add(differences?.Fact(expected[index], inAnyOrder ? UniqueCandidate(expected[index], remaining) : actual[index], index) ?? FactMismatch(index));
            }

            if (inAnyOrder && matched >= 0) remaining.RemoveAt(matched);
        }
    }

    static string FactMismatch(int index) => $"Fact at index {index} does not match the expected event contract and values.";

    static SemanticFact? UniqueCandidate(SemanticSpecificationEvent expected, IEnumerable<SemanticFact> facts)
    {
        var candidates = facts.Where(fact => fact.EventContract == expected.EventContract).Take(2).ToArray();
        return candidates.Length == 1 ? candidates[0] : null;
    }

    static bool FactMatches(SemanticSpecificationEvent expected, SemanticFact actual, SemanticEventRoute? route) =>
        expected.EventContract == actual.EventContract && ValuesEqual(expected.Values, actual.Values) &&
        SemanticSpecificationFactAssertions.RouteMatches(expected, actual, route) &&
        SemanticSpecificationFactAssertions.ContextMatches(expected, actual);

    static void CompareReadModels(
        ImmutableArray<SemanticSpecificationReadModel> expected,
        ImmutableArray<SemanticReadModelInstance> actual,
        ImmutableArray<string>.Builder failures,
        string description,
        SemanticSpecificationDifferences? differences,
        bool exactly = false)
    {
        foreach (var state in expected)
        {
            var match = actual.SingleOrDefault(value =>
                value.ReadModel == state.ReadModel && SemanticValueRules.AreEqual(value.Key, state.Key));
            if (match is null || !(exactly || state.Exactly ? ValuesEqual(state.Values, match.Values) : ValuesContain(state.Values, match.Values)))
            {
                failures.Add(differences?.State(state, match, description, exactly || state.Exactly) ??
                    $"Expected {description} '{state.ReadModel}' with key '{state.Key}' was not found with matching values.");
            }
        }
    }

    static void CompareQueries(
        SemanticExecutionPlan plan,
        ImmutableArray<SemanticSpecificationQueryResult> expected,
        ImmutableArray<SemanticQueryResult> actual,
        ImmutableArray<string>.Builder failures,
        SemanticSpecificationDifferences? differences)
    {
        if (expected.Length != actual.Length)
        {
            failures.Add($"Expected {expected.Length} query result(s), got {actual.Length}.");
            if (differences is not null)
            {
                if (!expected.IsEmpty)
                {
                    failures.Add($"Expected queries: {string.Join(", ", expected.Select(query => plan.Queries[query.Query].Name))}.");
                }

                failures.Add($"Actual queries: {string.Join(", ", actual.Select(query => plan.Queries[query.Query].Name).DefaultIfEmpty("none"))}.");
            }
            return;
        }

        for (var index = 0; index < expected.Length; index++)
        {
            var description = differences is null ? $"query result at index {index}" : $"Query '{plan.Queries[expected[index].Query].Name}' row";
            if (expected[index].Query != actual[index].Query || !SemanticValueRules.AreEqual(expected[index].Key, actual[index].Key) ||
                !SemanticQueryFilterRules.SameValues(expected[index].Filters, actual[index].Filters))
            {
                failures.Add(differences?.Query(expected[index], actual[index], index) ?? $"Query result at index {index} identifies the wrong query or key.");
                continue;
            }

            CompareReadModels(expected[index].Results, actual[index].Results, failures, description, differences, expected[index].Exactly);
            if (expected[index].Results.Length != actual[index].Results.Length)
            {
                var query = differences is null ? $"Query result at index {index}" : $"Query '{plan.Queries[expected[index].Query].Name}'";
                failures.Add($"{query} expected {expected[index].Results.Length} row(s), got {actual[index].Results.Length}.");
            }
        }
    }

    // A missing property is not null: only a present SemanticNullValue matches an asserted null.
    static bool ValuesContain(
        ImmutableArray<SemanticPropertyValue> expected,
        ImmutableArray<SemanticPropertyValue> actual) =>
        expected.All(value =>
            actual.SingleOrDefault(candidate => candidate.TargetProperty == value.TargetProperty) is { } candidate &&
            SemanticValueRules.AreEqual(value.Value, candidate.Value));

    static bool ValuesEqual(
        ImmutableArray<SemanticPropertyValue> expected,
        ImmutableArray<SemanticPropertyValue> actual) =>
        expected.Length == actual.Length && expected.All(value =>
            actual.SingleOrDefault(candidate => candidate.TargetProperty == value.TargetProperty) is { } candidate &&
            SemanticValueRules.AreEqual(value.Value, candidate.Value));
}
