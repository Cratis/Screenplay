// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Checks the facts a command would append against the plan's append-time constraints, the way Chronicle checks
/// an append before it commits.
/// </summary>
/// <remarks>
/// <para>
/// Each fact is checked in append order against the existing world plus the facts appended before it in the same
/// command, mirroring Chronicle's per-append batch claims (Chronicle <c>Kernel/Core/Events/Constraints/ConstraintBatchClaims.cs:38-92</c>).
/// One violating fact rejects the whole command, as one violating event fails the whole append (Chronicle
/// <c>Kernel/Core/EventSequences/EventSequence.cs:342-350</c>).
/// </para>
/// <para>
/// A fact with a null event source is attributed to the event source of the fact being checked: specifications
/// replay their <c>given</c> events onto the event source under test, and ESM v1 carries no explicit event source
/// for them.
/// </para>
/// </remarks>
static class SemanticConstraintEnforcement
{
    internal static SemanticRejected? CheckAppend(
        SemanticExecutionPlan plan, SemanticWorld world, ImmutableArray<SemanticFact> facts, bool collectRefusalDetails = false) =>
        Reject(world, FindViolations(plan, world.Facts, facts), collectRefusalDetails);

    internal static SemanticRejected? CheckPublications(
        SemanticExecutionPlan plan,
        SemanticWorld world,
        ImmutableArray<SemanticFact> primaryFacts,
        ImmutableArray<SemanticFact> publications,
        bool collectRefusalDetails = false)
    {
        // Publications follow the primary facts. Preserve the legacy uniqueness contract for derived effects.
        if (publications.IsEmpty || !plan.Constraints.Values.Any(IsInterval)) return null;
        return Reject(world, FindPublicationOverlaps(plan, world.Facts.AddRange(primaryFacts), publications), collectRefusalDetails);
    }

    /// <summary>
    /// Gets the message a violation reports.
    /// </summary>
    /// <param name="constraint">The violated constraint.</param>
    /// <returns>The declared message, or a default that names the constraint and never the colliding value.</returns>
    internal static string MessageFor(SemanticConstraint constraint) => constraint.Message ?? constraint.Kind switch
    {
        SemanticConstraintKind.UniquePropertyValue => $"Constraint '{constraint.Name}' is violated: another event source already holds the constrained value.",
        SemanticConstraintKind.NonOverlappingInterval => $"Constraint '{constraint.Name}' is violated: another event source already holds an overlapping interval.",
        _ => $"Constraint '{constraint.Name}' is violated: the event source already has the constrained event."
    };

    // An event source holds at most one claim per constraint: a newer constrained event replaces its claim, so it
    // may claim its own value again or change it (Chronicle Kernel/Storage.MongoDB/Events/Constraints/UniqueConstraintsStorage.cs:40,67-70).
    // A releasing event drops the claim (Chronicle Kernel/Core/Events/Constraints/UniqueConstraintIndexUpdater.cs:28-31).
    internal static bool ViolatesUniqueValue(SemanticConstraint constraint, SemanticFact candidate, ImmutableArray<SemanticFact> history)
    {
        var value = ConstrainedValue(constraint, candidate);
        if (value.IsEmpty)
        {
            return false;
        }

        var claims = new List<(SemanticValue Owner, ImmutableArray<SemanticValue> Value)>();
        foreach (var fact in history)
        {
            var owner = SourceOf(fact, candidate.Destination);
            var releases = constraint.ReleasedBy.Contains(fact.EventContract);
            if (!releases && Target(constraint, fact.EventContract) is null)
            {
                continue;
            }

            claims.RemoveAll(_ => SemanticValueRules.AreEqual(_.Owner, owner));
            var claimed = releases ? [] : ConstrainedValue(constraint, fact);
            if (!claimed.IsEmpty)
            {
                claims.Add((owner, claimed));
            }
        }

        return claims.Exists(claim =>
            !SemanticValueRules.AreEqual(claim.Owner, candidate.Destination) &&
            SameValue(claim.Value, value, constraint.IgnoreCasing));
    }

    // The event source's own stream decides: a constrained event is open until a releasing event follows it
    // (Chronicle Kernel/Storage.MongoDB/Events/Constraints/UniqueEventTypesConstraintsStorage.cs:44-65).
    internal static bool ViolatesUniqueOccurrence(SemanticConstraint constraint, SemanticFact candidate, ImmutableArray<SemanticFact> history)
    {
        var open = false;
        foreach (var fact in history.Where(_ => SemanticValueRules.AreEqual(SourceOf(_, candidate.Destination), candidate.Destination)))
        {
            if (constraint.ReleasedBy.Contains(fact.EventContract))
            {
                open = false;
            }
            else if (Target(constraint, fact.EventContract) is not null)
            {
                open = true;
            }
        }

        return open;
    }

    // Null values are skipped, and a fact whose constrained values are all null claims and checks nothing
    // (Chronicle Kernel/Core/Events/Constraints/UniqueConstraintDefinitionExtensions.cs:32-40, UniqueConstraintValidator.cs:32-36).
    internal static ImmutableArray<SemanticValue> ConstrainedValue(SemanticConstraint constraint, SemanticFact fact) =>
    [
        .. Target(constraint, fact.EventContract)!.Properties
            .Select(property => fact.Values.FirstOrDefault(_ => _.TargetProperty == property)?.Value)
            .Where(_ => _ is not null and not SemanticNullValue)
            .Select(_ => _!)
    ];

    // Ignoring casing compares text values in invariant lower case, as Chronicle does before hashing
    // (Chronicle Kernel/Core/Events/Constraints/UniqueConstraintDefinitionExtensions.cs:53-61).
    internal static bool SameValue(ImmutableArray<SemanticValue> left, ImmutableArray<SemanticValue> right, bool ignoreCasing) =>
        left.Length == right.Length && left.Zip(right).All(pair => (pair.First, pair.Second, ignoreCasing) switch
        {
            (SemanticTextValue first, SemanticTextValue second, true) =>
                string.Equals(first.Value.ToLowerInvariant(), second.Value.ToLowerInvariant(), StringComparison.Ordinal),
            _ => SemanticValueRules.AreEqual(pair.First, pair.Second)
        });

    internal static SemanticConstraintTarget? Target(SemanticConstraint constraint, SemanticId eventContract) =>
        constraint.Targets.FirstOrDefault(_ => _.EventContract == eventContract);

    internal static SemanticValue SourceOf(SemanticFact fact, SemanticValue candidate) =>
        fact.Destination is SemanticNullValue ? candidate : fact.Destination;

    static SemanticRejected? Reject(SemanticWorld world, IEnumerable<SemanticConstraint> violations, bool collectRefusalDetails)
    {
        try
        {
            using var enumerator = violations.GetEnumerator();
            if (!enumerator.MoveNext()) return null;
            var first = enumerator.Current;
            var rejection = SemanticEvaluator.RejectWithMessage(world, SemanticRejectionCategory.Constraint, first.Name, MessageFor(first));
            if (!collectRefusalDetails) return rejection;

            var details = ImmutableArray.CreateBuilder<SemanticConstraintFailure>();
            do
            {
                var constraint = enumerator.Current;
                details.Add(new(constraint.Name, MessageFor(constraint)));
            }
            while (enumerator.MoveNext());

            return rejection with { ConstraintFailures = details.ToImmutable() };
        }
        catch (InvalidIntervalFact invalid)
        {
            return new SemanticRejected(world, SemanticRejectionCategory.Contract, null, invalid.Message);
        }
    }

    static IEnumerable<SemanticConstraint> FindViolations(
        SemanticExecutionPlan plan, ImmutableArray<SemanticFact> existing, ImmutableArray<SemanticFact> facts)
    {
        var constraints = plan.Constraints.Values.OrderBy(constraint => constraint.Name, StringComparer.Ordinal).ToArray();
        if (constraints.Length == 0) yield break;

        // Validate all interval values needed for this append before yielding any business violation.
        // Otherwise stopping at the first violation could hide a malformed interval.
        var overlaps = FindOverlaps(plan, constraints.Where(IsInterval).ToArray(), existing, facts).ToHashSet();
        for (var index = 0; index < facts.Length; index++)
        {
            var candidate = facts[index];
            var history = existing.AddRange(facts.Take(index));
            foreach (var constraint in constraints.Where(constraint => Target(constraint, candidate.EventContract) is not null))
            {
                if (IsInterval(constraint) ? overlaps.Contains((index, constraint)) : ViolatesUniqueness(constraint, candidate, history))
                    yield return constraint;
            }
        }
    }

    static IEnumerable<SemanticConstraint> FindPublicationOverlaps(
        SemanticExecutionPlan plan, ImmutableArray<SemanticFact> existing, ImmutableArray<SemanticFact> facts)
    {
        var intervals = plan.Constraints.Values.Where(IsInterval).OrderBy(constraint => constraint.Name, StringComparer.Ordinal).ToArray();
        var overlaps = FindOverlaps(plan, intervals, existing, facts).ToArray();
        foreach (var (_, constraint) in overlaps) yield return constraint;
    }

    static bool ViolatesUniqueness(SemanticConstraint constraint, SemanticFact candidate, ImmutableArray<SemanticFact> history) => constraint.Kind switch
    {
        SemanticConstraintKind.UniquePropertyValue => ViolatesUniqueValue(constraint, candidate, history),
        SemanticConstraintKind.UniqueEventOccurrence => ViolatesUniqueOccurrence(constraint, candidate, history),
        _ => throw new InvalidSemanticContract($"Constraint '{constraint.Name}' kind '{constraint.Kind}' has no evaluator.")
    };

    static bool IsInterval(SemanticConstraint constraint) => constraint.Kind == SemanticConstraintKind.NonOverlappingInterval;

    static IEnumerable<(int Index, SemanticConstraint Constraint)> FindOverlaps(
        SemanticExecutionPlan plan, SemanticConstraint[] intervals, ImmutableArray<SemanticFact> existing, ImmutableArray<SemanticFact> facts)
    {
        if (intervals.Length == 0) yield break;
        for (var index = 0; index < facts.Length; index++)
        {
            var candidate = facts[index];
            var matching = intervals.Where(constraint => Target(constraint, candidate.EventContract) is not null).ToArray();
            if (matching.Length == 0) continue;
            var history = existing.AddRange(facts.Take(index));
            foreach (var constraint in matching)
            {
                if (SemanticIntervalEnforcement.ViolatesNonOverlappingInterval(plan, constraint, candidate, history))
                    yield return (index, constraint);
            }
        }
    }
}
