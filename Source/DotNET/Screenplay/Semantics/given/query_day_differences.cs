// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.given;

// Source cannot carry 'compute' into an executable model yet, so these specifications add the fields to the bound graph.
public static class query_day_differences
{
    public const string Source =
        """
        concept DueDate : Date
        module Work
          feature Tasks
            slice StateView Browse
              readmodel Task
                name String key
                dueOn Date
                closedOn DueDate optional
                changedAt DateTime
              query Tasks => Task[]
              query JudgedTasks => Task[]
                calendar "Europe/Oslo"
                filter dueOn < today
                tone dueState
                  danger "Overdue" when dueOn < today
              query FindTask => Task optional
                by name String
            slice StateView Plan
              readmodel Milestone
                title String key
                reachedOn Date
              query Milestones => Milestone[]
              specification ReachedMilestone
                given readmodel Milestone
                  title = "Launch"
                  reachedOn = "2026-11-10"
                when query Milestones
                then result
                  title = "Launch"
        """;

    public static SemanticQueryDateOperand Today => new(null);

    public static ExecutableSemanticModel Model() => query_filter_source.Compile(Source).Model;

    public static SemanticId Property(SemanticApplication application, string name) => Slices(application)
        .SelectMany(slice => slice.ReadModels)
        .SelectMany(readModel => readModel.Properties)
        .Single(property => property.Name == name).Id;

    public static SemanticQueryDateOperand Operand(SemanticApplication application, string? property) =>
        property is null ? Today : new(Property(application, property));

    public static SemanticKeyedQuery Query(SemanticApplication application, string name) =>
        Slices(application).SelectMany(slice => slice.Queries).Single(query => query.Name == name);

    public static SemanticApplication WithQuery(SemanticApplication application, SemanticKeyedQuery changed) => WithSlices(
        application,
        slice => slice with { Queries = [.. slice.Queries.Select(query => query.Id == changed.Id ? changed : query)] });

    public static SemanticApplication WithSlices(SemanticApplication application, Func<SemanticSlice, SemanticSlice> change)
    {
        var module = application.Modules.Single();
        var feature = module.Features.Single();
        return application with { Modules = [module with { Features = [feature with { Slices = [.. feature.Slices.Select(change)] }] }] };
    }

    static ImmutableArray<SemanticSlice> Slices(SemanticApplication application) => application.Modules.Single().Features.Single().Slices;
}
