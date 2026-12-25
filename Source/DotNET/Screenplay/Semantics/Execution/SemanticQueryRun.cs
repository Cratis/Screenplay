// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Answers keyed queries of an execution request against a tentative world.
/// </summary>
/// <param name="plan">The capability-admitted plan.</param>
/// <param name="original">The world the request started from.</param>
/// <param name="tentative">The world the queries read.</param>
/// <param name="caller">The caller, when one is supplied.</param>
/// <param name="reducers"></param>
/// <param name="policies"></param>
/// <param name="tenant"></param>
/// <param name="calendarContext"></param>
/// <param name="cancellationToken"></param>
sealed class SemanticQueryRun(
    SemanticExecutionPlan plan,
    SemanticWorld original,
    SemanticWorld tentative,
    SemanticCaller? caller,
    SemanticReducerBodyExecution reducers,
    SemanticPolicyBodyExecution policies,
    string? tenant,
    SemanticCalendarContext calendarContext,
    CancellationToken cancellationToken)
{
    /// <summary>
    /// Answers one query request.
    /// </summary>
    /// <param name="queryRequest">The query request.</param>
    /// <param name="result">The answer when the query is accepted.</param>
    /// <returns>The refusal, or <see langword="null"/> when the query was answered.</returns>
    public SemanticExecutionResult? Answer(SemanticQueryRequest queryRequest, out SemanticQueryResult? result)
    {
        result = null;
        if (!plan.Queries.TryGetValue(queryRequest.Query, out var query))
        {
            return new SemanticUnsupported(original, SemanticExecutionCapability.Query, $"Query '{queryRequest.Query}' is not in the execution plan.");
        }

        if (plan.UnadmittedArtifacts.Contains(query.Id) || plan.IsUnadmittedReadModel(query.ReadModel))
        {
            return new SemanticUnsupported(original, SemanticExecutionCapability.Query, $"Query '{query.Name}' or its read model was not admitted by scoped execution-plan compilation.");
        }

        if (RefuseReducer(query.ReadModel, SemanticExecutionCapability.Query) is { } reducerRefusal)
        {
            return reducerRefusal;
        }

        if (SemanticCallerQueryKeys.Fill(query, queryRequest.Key, caller) is not { } key)
        {
            return new SemanticRejected(original, SemanticRejectionCategory.Unauthorized, null, "Caller identity is required.");
        }
        queryRequest = queryRequest with { Key = key };

        if (Authorize(query, key) is { } authorizationRefusal)
        {
            return authorizationRefusal;
        }

        if (ValidateArguments(query, queryRequest) is { } argumentRefusal)
        {
            return argumentRefusal;
        }

        var results = tentative.ReadModels
            .Where(instance => instance.ReadModel == query.ReadModel &&
                (query.KeyParts.IsEmpty || SemanticValueRules.AreEqual(instance.Key, queryRequest.Key)) &&
                (query.KeyProperty is null || instance.Values.Any(value =>
                    value.TargetProperty == query.KeyProperty && SemanticValueRules.AreEqual(value.Value, queryRequest.Key))) &&
                queryRequest.Filters.All(filterValue => MatchesFilter(instance, query.Filters.Single(filter => filter.Id == filterValue.Filter), filterValue.Value)))
            .ToImmutableArray();
        if (query.Narrowing is not null)
        {
            var narrowed = Narrow(query, results);
            if (narrowed.Refusal is not null) return narrowed.Refusal;
            results = narrowed.Rows;
        }

        if (query.Where is not null || query.Tones is not null || !query.ComputedFields.IsEmpty)
        {
            var usesClock = SemanticClockUsage.UsesQueryClock(query.Tones, query.Where, query.ComputedFields);
            SemanticClockContext? clock = null;
            var instant = queryRequest.QueryClock ?? calendarContext.Occurred;
            if (usesClock && query.Where is { } rowFilter && instant is null && (query.ComputedFields.IsEmpty || SemanticQueryTone.UsesClockIn(rowFilter)))
                return new SemanticRejected(original, SemanticRejectionCategory.Contract, null, "A query with a clock-based filter needs the execution instant.");
            if (usesClock && (clock = SemanticCalendar.ResolveQuery(plan.Model.Application, query, calendarContext with { Occurred = instant }, out var failure)) is null)
            {
                return new SemanticRejected(original, SemanticRejectionCategory.Contract, null, failure!);
            }

            try
            {
                if (query.Where is { } where)
                    results = SemanticQueryToneEvaluation.KeepMatchingRows(where, plan, query.ReadModel, clock, results);
                if (query.Tones is { } tone)
                    results = new SemanticQueryToneEvaluation(query, tone, plan, clock).Decorate(results);
                results = new SemanticQueryComputedFieldEvaluation(query, plan.ReadModels[query.ReadModel], clock).Decorate(results);
            }
            catch (InvalidSemanticContract exception)
            {
                return new SemanticRejected(original, SemanticRejectionCategory.Contract, null, exception.Message);
            }
            catch (ArgumentOutOfRangeException)
            {
                return new SemanticRejected(original, SemanticRejectionCategory.Contract, null, query.Where is null ? "Query tone clock offset is outside the supported calendar range." : "Query clock offset is outside the supported calendar range.");
            }
        }

        result = new(query.Id, queryRequest.Key, results)
        {
            Filters = [.. query.Filters.Select(filter => queryRequest.Filters.SingleOrDefault(value => value.Filter == filter.Id))
                .OfType<SemanticQueryFilterValue>()]
        };
        return null;
    }

    /// <summary>
    /// Refuses when any read model in the tentative world is built by a reducer.
    /// </summary>
    /// <returns>The refusal, or <see langword="null"/> when no read model is reducer-backed.</returns>
    public SemanticExecutionResult? RefuseReducerBackedWorld()
    {
        foreach (var instance in tentative.ReadModels)
        {
            if (plan.IsUnadmittedReadModel(instance.ReadModel))
            {
                return new SemanticUnsupported(original, SemanticExecutionCapability.Projection, $"Read model '{instance.ReadModel}' was not admitted by scoped execution-plan compilation.");
            }

            if (RefuseReducer(instance.ReadModel, SemanticExecutionCapability.Projection) is { } refusal)
            {
                return refusal;
            }
        }

        return null;
    }

    static bool MatchesFilter(SemanticReadModelInstance row, SemanticQueryFilter filter, SemanticValue argument)
    {
        if (filter.Match is not { } match)
            return row.Values.Any(value => value.TargetProperty == filter.Property && SemanticValueRules.AreEqual(value.Value, argument));

        if (argument is SemanticTextValue { Value.Length: 0 }) return true;

        return SemanticConditionEvaluator.Evaluate(match, new(
            ImmutableDictionary<SemanticId, SemanticValue>.Empty,
            ResolveProperty: property => property == filter.Id ? argument :
                row.Values.FirstOrDefault(value => value.TargetProperty == property)?.Value ?? SemanticValue.Null,
            FoldCase: true));
    }

    SemanticExecutionResult? ValidateArguments(SemanticKeyedQuery query, SemanticQueryRequest queryRequest)
    {
        if ((SemanticEvaluator.ValidateQueryKey(plan, query, queryRequest.Key) ??
             SemanticEvaluator.ValidateQueryFilters(plan, query, queryRequest.Filters)) is { } queryRejection)
        {
            return new SemanticRejected(original, SemanticRejectionCategory.Contract, null, queryRejection);
        }

        if (SemanticEvaluator.UnsupportedQueryValidation(plan, query, queryRequest.Filters) is { } rule)
        {
            return new SemanticUnsupported(original, SemanticExecutionCapability.Query, $"{rule} has an opaque validation predicate and requires a target provider.");
        }

        var failures = SemanticEvaluator.ValidateQueryConcepts(plan, query, queryRequest.Key, queryRequest.Filters);
        if (!failures.IsEmpty)
        {
            return SemanticEvaluator.RejectWithMessage(original, SemanticRejectionCategory.Validation, null, failures[0].Message) with { ValidationFailures = failures };
        }

        return null;
    }

    SemanticUnsupported? RefuseReducer(SemanticId readModel, SemanticExecutionCapability capability) =>
        SemanticEvaluator.AllReducers(plan).FirstOrDefault(reducer => reducer.ReadModel == readModel && !reducers.CanExecute(plan, reducer)) is { } reducer
            ? new SemanticUnsupported(
                original,
                capability,
                $"Reducer '{reducer.Name}' has opaque transitions and requires a target provider to compute read-model state.")
            : null;

    // Row narrowing: each row is judged by the policy with the row's own values as the artifact. A denied row is
    // dropped, never refused, so the caller sees only the rows the recorded state allows (decision 0154).
    (ImmutableArray<SemanticReadModelInstance> Rows, SemanticExecutionResult? Refusal) Narrow(SemanticKeyedQuery query, ImmutableArray<SemanticReadModelInstance> rows)
    {
        var readModel = plan.ReadModels[query.ReadModel];
        var names = readModel.Properties.ToDictionary(property => property.Id, property => property.Name);
        var kept = ImmutableArray.CreateBuilder<SemanticReadModelInstance>();
        foreach (var row in rows)
        {
            var values = new Dictionary<string, SemanticValue>(StringComparer.Ordinal);
            foreach (var value in row.Values)
            {
                if (names.TryGetValue(value.TargetProperty, out var name)) values[name] = value.Value;
            }

            var decision = SemanticPolicyEvaluation.Evaluate(
                query.Narrowing,
                plan,
                caller,
                values,
                row.Key,
                readModel.Properties,
                bodies: policies,
                tenant: tenant,
                occurred: calendarContext.Occurred,
                hasPolicySubject: false,
                readModels: tentative.ReadModels,
                cancellationToken: cancellationToken);
            if (decision.Outcome == SemanticPolicyOutcome.Unsupported)
            {
                return (rows, new SemanticUnsupported(original, SemanticExecutionCapability.Authorization, decision.Details ?? $"Policy '{decision.Policy}' has an opaque predicate and requires a target provider."));
            }

            if (decision.Outcome == SemanticPolicyOutcome.Allow) kept.Add(row);
        }

        return (kept.ToImmutable(), null);
    }

    SemanticExecutionResult? Authorize(SemanticKeyedQuery query, SemanticValue key)
    {
        var arguments = query.Argument is null
            ? new Dictionary<string, SemanticValue>(StringComparer.Ordinal)
            : new Dictionary<string, SemanticValue>(StringComparer.Ordinal) { [query.Argument.Name] = key };
        var properties = query.Argument is null
            ? []
            : new[] { new SemanticProperty(query.Argument.Id, query.Argument.Name, query.Argument.Type, false) };
        if (key is SemanticCompositeValue composite)
        {
            foreach (var part in query.KeyParts)
            {
                if (composite.Properties.FirstOrDefault(value => value.TargetProperty == part.KeyProperty) is { } value) arguments[part.Name] = value.Value;
            }
            properties = [.. properties, .. query.KeyParts.Select(part => new SemanticProperty(part.Id, part.Name, part.Type, false))];
        }
        var authorization = SemanticPolicyEvaluation.Evaluate(
            query.Authorization,
            plan,
            caller,
            arguments,
            key,
            properties,
            bodies: policies,
            tenant: tenant,
            occurred: calendarContext.Occurred,
            hasPolicySubject: query.Argument is not null && query.KeyParts.IsEmpty,
            readModels: tentative.ReadModels,
            cancellationToken: cancellationToken);
        return authorization.Outcome switch
        {
            SemanticPolicyOutcome.Unsupported => new SemanticUnsupported(
                original,
                SemanticExecutionCapability.Authorization,
                authorization.Details ?? $"Policy '{authorization.Policy}' has an opaque predicate and requires a target provider."),
            SemanticPolicyOutcome.Deny => new SemanticRejected(original, SemanticRejectionCategory.Unauthorized, null, "Caller is not authorized."),
            _ => null
        };
    }
}
