// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Finds the scoped projection constructs the reference evaluator does not execute, so plan creation fails closed on them.
/// </summary>
static class SemanticScopedProjectionIssues
{
    /// <summary>
    /// Gets the plan issues of one projection.
    /// </summary>
    /// <param name="projection">The projection.</param>
    /// <returns>The issues; empty for a flat projection.</returns>
    internal static IEnumerable<SemanticPlanIssue> For(SemanticProjection projection)
    {
        if (projection.Target == SemanticProjectionTargetKind.Event)
        {
            foreach (var issue in SemanticEventPublication.IssuesFor(projection))
            {
                yield return issue;
            }

            yield break;
        }

        if (projection.Scope is not { } scope)
        {
            yield break;
        }

        // Chronicle's engine wires a projection-level 'remove via join' as a pull from a child collection at the root path
        // (ProjectionFactory.SetupRemovedWithJoin, ProjectionFactory.cs:297-308), while its documentation promises a delete.
        if (!scope.JoinRemovals.IsEmpty)
        {
            yield return Block(projection, "A 'remove via join' on a projection's own level has no verified meaning: Chronicle's engine wires it as a child removal (ProjectionFactory.cs:297-308).");
        }

        // An 'all' subscription reaches events other blocks own through their own key resolvers (ProjectionFactory.cs:616-631);
        // only the combination with from, join and every mappings on the projection's own level is modeled.
        if (scope.Every is { SubscribesToAllEvents: true } &&
            (!scope.Removals.IsEmpty || !scope.Children.IsEmpty || !scope.Nested.IsEmpty))
        {
            yield return Block(projection, "An 'all' block beside removals, children or nested objects has no verified reference semantics.");
        }

        foreach (var issue in Walk(projection, scope, false, false))
        {
            yield return issue;
        }
    }

    static IEnumerable<SemanticPlanIssue> Walk(SemanticProjection projection, SemanticProjectionScope scope, bool nested, bool hasParent)
    {
        // Chronicle 19.99.1 wires joins inside root-level nested objects, but not nested objects in children.
        if (nested && hasParent && !scope.Joins.IsEmpty)
        {
            yield return Block(projection, "A join inside a nested object under children is not wired by Chronicle's engine.");
        }

        if (nested && (!scope.Children.IsEmpty || !scope.JoinRemovals.IsEmpty))
        {
            yield return Block(projection, "A children block or 'remove via join' inside a nested object is not wired by Chronicle's engine.");
        }

        if (scope.From.SelectMany(_ => _.Mappings).Any(_ => UnsupportedMapping(_, !nested)) ||
            scope.Joins.Any(_ => UsesEventContext(_.Key) || _.Mappings.Any(mapping => UnsupportedMapping(mapping, false))) ||
            (scope.Every?.Mappings.Any(_ => UnsupportedMapping(_, !nested && scope.Joins.IsEmpty)) ?? false) ||
            scope.From.Any(_ => UsesEventContext(_.Key) || UsesEventContext(_.ParentKey)) ||
            scope.Removals.Any(_ => UsesEventContext(_.Key) || UsesEventContext(_.ParentKey)) ||
            scope.JoinRemovals.Any(_ => UsesEventContext(_.Key)))
        {
            yield return new(
                projection.Id,
                SemanticPlanIssueKind.UnsupportedEventContext,
                "Event context is supported only for event source identity, occurred and causedBy subject, name and userName property assignments in from, every and children scopes; occurred and causedBy are unsupported in keys, joins, arithmetic, every mappings with joins and nested objects. Templates can read occurrence time and those three causedBy members from their source event.");
        }

        foreach (var issue in scope.Children.SelectMany(_ => Walk(projection, _.Scope, nested, true)).Concat(scope.Nested.SelectMany(_ => Walk(projection, _.Scope, true, hasParent))))
        {
            yield return issue;
        }
    }

    static bool UnsupportedMapping(SemanticProjectionMapping mapping, bool allowOccurred) =>
        (mapping.Source is SemanticProjectionTemplate template && template.Parts.Any(part => UnsupportedTemplateContext(part.Value))) ||
        UnsupportedContext(mapping.Factor) ||
        (UnsupportedContext(mapping.Source) && !(allowOccurred && mapping.Operation is SemanticProjectionOperation.Set or SemanticProjectionOperation.SetOnce &&
            mapping.Source is SemanticProjectionEventContextValue context && (string.Equals(context.Path, "occurred", StringComparison.Ordinal) || SemanticScopedProjection.IsCausedByPath(context.Path)) && mapping.Factor is null));

    static bool UnsupportedTemplateContext(SemanticProjectionValue? value) =>
        value is SemanticProjectionEventContextValue { Path: not ("occurred" or "eventSourceId") } context &&
            !SemanticScopedProjection.IsCausedByPath(context.Path);

    static bool UsesEventContext(SemanticProjectionKey? key) => key switch
    {
        SemanticProjectionValueKey value => UnsupportedContext(value.Value),
        SemanticProjectionCompositeKey composite => composite.Parts.Any(_ => UnsupportedContext(_.Value)),
        SemanticProjectionPartsKey parts => parts.Parts.Any(part => UnsupportedContext(part.Value)),
        _ => false
    };

    static bool UnsupportedContext(SemanticProjectionValue? value) =>
        value is SemanticProjectionEventContextValue { Path: not "eventSourceId" };

    static SemanticPlanIssue Block(SemanticProjection projection, string details) =>
        new(projection.Id, SemanticPlanIssueKind.UnsupportedProjectionBlock, $"Projection '{projection.Name}': {details}");
}
