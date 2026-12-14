// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Projects one fact through a scoped projection with the reference semantics of Chronicle's projection engine.
/// </summary>
/// <param name="plan">The execution plan.</param>
/// <param name="projection">The scoped projection.</param>
/// <param name="validator">The value validator.</param>
/// <param name="observed">The facts observed before the current one, used to back-fill joins.</param>
/// <param name="pending">The world's pending child occurrences.</param>
/// <remarks>
/// Instance removal deletes the instance; a child is upserted by identity (Chronicle <c>ProjectionEventContextExtensions.cs:180-202</c>);
/// a nested object is created on first touch, merged and cleared to null; a root join matches its joined property while a child join
/// matches the child's identity, and neither creates an instance; a from event re-reads the latest joined event
/// (<c>ProjectionEventContextExtensions.cs:89-125</c>); <c>every</c> mappings run with the level's from and join events
/// (<c>ProjectionFactory.cs:589-701</c>). An update-only root from applies the same mappings and ordinary join handling on a hit,
/// but never creates a row, defers a miss or participates in backfill. Constructs outside this are plan issues (<see cref="SemanticScopedProjectionIssues"/>).
/// </remarks>
internal sealed partial class SemanticScopedProjection(
    SemanticExecutionPlan plan,
    SemanticProjection projection,
    SemanticValueValidator validator,
    IReadOnlyList<SemanticFact> observed,
    List<SemanticScopedProjection.DeferredChild> pending)
{
    readonly SemanticReadModel _readModel = plan.ReadModels[projection.ReadModel];
    readonly Dictionary<SemanticId, SemanticCompositeType> _types = plan.Model.Application.Types.ToDictionary(_ => _.Id);
    readonly Dictionary<SemanticId, SemanticProperty> _properties = plan.ReadModels[projection.ReadModel].Properties
        .Concat(plan.Model.Application.Types.SelectMany(_ => _.Properties))
        .ToDictionary(_ => _.Id);
    readonly List<Document> _documents = [];
    SemanticFact _fact = null!;
    SemanticExecutionFailure? _failure;

    // Scopes whose 'every include children' mappings already ran for the current fact (Chronicle subscribes them once
    // per event type to the level's own event stream, ChildEveryEventMappings.cs:55-71). Null during deferred replay.
    HashSet<SemanticProjectionScope>? _ancestorsApplied;
    bool _replayingDeferred;

    /// <summary>
    /// Projects one fact.
    /// </summary>
    /// <param name="instances">The world's read-model instances, updated in place when the fact projects.</param>
    /// <param name="fact">The fact.</param>
    /// <returns>The failure, or <see langword="null"/> when the fact projected.</returns>
    internal SemanticExecutionFailure? Apply(List<SemanticReadModelInstance> instances, SemanticFact fact)
    {
        _fact = fact;
        _documents.AddRange(instances
            .Where(_ => _.ReadModel == _readModel.Id)
            .Select(_ => new Document(_.Key, _.Values.ToDictionary(value => value.TargetProperty, value => value.Value))));
        var scope = projection.Scope!;
        var root = new Level([], [], Properties(_readModel.Properties));
        var handled = Process(scope, root);
        if (!handled && _failure is null)
        {
            ApplyAllEvents(scope, root);
        }

        if (_failure is null && handled)
        {
            // Each resolved deferred child gives its event to its ancestors again (ResolveFutures.ProvideToAncestors:207-219).
            _ancestorsApplied = null;
            _replayingDeferred = true;
            ResolvePending();
        }

        if (_failure is null)
        {
            Complete();
        }

        if (_failure is not null)
        {
            return _failure;
        }

        instances.RemoveAll(_ => _.ReadModel == _readModel.Id);
        instances.AddRange(_documents.Where(_ => !_.Removed).Select(_ => new SemanticReadModelInstance(
            _readModel.Id,
            _.Key,
            [.. _readModel.Properties.Select(property => new SemanticPropertyValue(property.Id, _.State.GetValueOrDefault(property.Id, SemanticValue.Null)))])));
        return null;
    }

    void ApplyAllEvents(SemanticProjectionScope scope, Level root)
    {
        // 'all' covers event types no block names, keyed by the event source identity (ProjectionFactory.cs:616-631).
        if (scope.Every is { SubscribesToAllEvents: true } every && EventSource() is { } key)
        {
            var document = RootDocument(key, true)!;
            Apply(document.State, every.Mappings, root.Targets, _fact, scope.Joins.IsEmpty);
        }
    }

    bool Process(SemanticProjectionScope scope, Level level)
    {
        var handled = ProcessFrom(scope, level);
        handled |= ProcessJoins(scope, level);
        handled |= ProcessRemovals(scope, level);
        handled |= ProcessJoinRemovals(scope, level);

        foreach (var children in scope.Children)
        {
            handled |= Process(children.Scope, ChildLevel(children, scope, level));
        }

        foreach (var nested in scope.Nested)
        {
            var composite = _types[level.Targets[nested.Property].Type.Target];
            handled |= Process(nested.Scope, level with { Nested = [.. level.Nested, nested.Property], Targets = Properties(composite.Properties) });
        }

        return handled;
    }

    bool ProcessFrom(SemanticProjectionScope scope, Level level)
    {
        var handled = false;
        foreach (var from in scope.From)
        {
            if (from.EventContract == _fact.EventContract)
            {
                handled = true;
                ApplyFrom(from, scope, level);
            }
        }

        return handled;
    }

    bool ProcessJoins(SemanticProjectionScope scope, Level level)
    {
        var handled = false;
        foreach (var join in scope.Joins)
        {
            if (join.EventContract == _fact.EventContract)
            {
                handled = true;
                ApplyJoin(join, scope, level);
            }
        }

        return handled;
    }

    bool ProcessRemovals(SemanticProjectionScope scope, Level level)
    {
        var handled = false;
        foreach (var removal in scope.Removals)
        {
            if (removal.EventContract == _fact.EventContract)
            {
                handled = true;
                ApplyRemoval(removal, scope, level);
            }
        }

        return handled;
    }

    bool ProcessJoinRemovals(SemanticProjectionScope scope, Level level)
    {
        var handled = false;
        foreach (var removal in scope.JoinRemovals)
        {
            if (removal.EventContract == _fact.EventContract)
            {
                handled = true;
                ApplyJoinRemoval(removal, level);
            }
        }

        return handled;
    }

    void ApplyFrom(SemanticProjectionFrom from, SemanticProjectionScope scope, Level level)
    {
        var located = from.UpdateOnly ? Locate(level, from.Key, null, create: false) : LocateFrom(from, scope, level);
        if (located is not { } location)
        {
            return;
        }

        ApplyAncestors(location, level);
        Modify(location, create: !from.UpdateOnly, target =>
        {
            Apply(target, from.Mappings, level.Targets, _fact, level.Nested.IsEmpty);
            Apply(target, scope.Every?.Mappings ?? [], level.Targets, _fact, level.Nested.IsEmpty && scope.Joins.IsEmpty);
            BackfillJoins(target, from, scope, level);
        });
    }

    // A root join matches its joined property; a child join matches the child's identity. Neither creates an instance.
    void ApplyJoin(SemanticProjectionJoin join, SemanticProjectionScope scope, Level level)
    {
        if ((join.Key is null ? EventSource() : Key(join.Key)) is not { } value)
        {
            return;
        }

        foreach (var location in Elements(level.Address).ToArray())
        {
            Modify(location with { Nested = level.Nested }, false, target =>
            {
                var matchProperty = level.Address.IsEmpty ? join.On : level.Address[^1].IdentifiedBy;
                if (target.TryGetValue(matchProperty, out var on) && SemanticValueRules.AreEqual(on, value))
                {
                    Apply(target, join.Mappings, level.Targets, _fact, false);
                    Apply(target, scope.Every?.Mappings ?? [], level.Targets, _fact, false);
                }
            });
        }
    }

    // Chronicle re-reads the latest joined event when a from event projects (ProjectionFactory.SetupJoinsForFromDefinition,
    // ProjectionFactory.cs:736-784): at a projection's own level for joins on a property the from maps or on the key property,
    // inside children for joins on the identity. Root-level nested scopes resolve against their own mapped properties.
    void BackfillJoins(Dictionary<SemanticId, SemanticValue> target, SemanticProjectionFrom from, SemanticProjectionScope scope, Level level)
    {
        if (scope.Joins.IsEmpty) return;
        var identifier = level.Address.IsEmpty ? _readModel.Properties.Single(_ => _.IsIdentifier).Id : level.Address[^1].IdentifiedBy;
        foreach (var join in scope.Joins.Where(join => join.On == identifier || (level.Address.IsEmpty && from.Mappings.Any(_ => _.Target.Length == 1 && _.Target[0] == join.On))))
        {
            if (!target.TryGetValue(join.On, out var on) || on is SemanticNullValue)
            {
                continue;
            }

            var joined = observed.LastOrDefault(candidate => candidate.EventContract == join.EventContract && MatchesJoinKey(join, candidate, on));
            if (joined is not null)
            {
                Apply(target, join.Mappings, level.Targets, joined, false);
            }
        }
    }

    bool MatchesJoinKey(SemanticProjectionJoin join, SemanticFact candidate, SemanticValue on)
    {
        var current = _fact;
        try
        {
            _fact = candidate;
            return (join.Key is null ? EventSource() : Key(join.Key)) is { } key && SemanticValueRules.AreEqual(key, on);
        }
        finally
        {
            _fact = current;
        }
    }

    // In a nested object a removal clears it back to null; at a projection's own level it deletes the instance; inside children
    // it removes one child (Chronicle ProjectionFactory.cs:277-295, 459-465).
    void ApplyRemoval(SemanticProjectionRemoval removal, SemanticProjectionScope scope, Level level)
    {
        if (!level.Nested.IsEmpty)
        {
            if (LocateRemoval(removal, scope, level) is { } enclosing)
            {
                ApplyAncestors(enclosing, level);
                Modify(enclosing with { Nested = level.Nested[..^1] }, false, target => target[level.Nested[^1]] = SemanticValue.Null);
            }

            return;
        }

        if (level.Address.IsEmpty)
        {
            if (Key(removal.Key) is { } key && RootDocument(key, false) is { } document)
            {
                document.Removed = true;
            }

            return;
        }

        if (LocateRemoval(removal, scope, level) is { } location)
        {
            ApplyAncestors(location, level);
            RemoveElement(location);
        }
    }

    // 'remove via join' removes every child with the identity across all parents (Chronicle ProjectionFactory.cs:297-308).
    void ApplyJoinRemoval(SemanticProjectionJoinRemoval removal, Level level)
    {
        if (level.Address.IsEmpty || Key(removal.Key) is not { } key)
        {
            return;
        }

        foreach (var location in Elements(level.Address).Where(_ => SemanticValueRules.AreEqual(_.Steps[^1].Identity, key)).ToArray())
        {
            RemoveElement(location);
        }
    }

    Location? Locate(Level level, SemanticProjectionKey key, SemanticProjectionKey? parentKey, bool create)
    {
        if (Key(key) is not { } identity)
        {
            return null;
        }

        if (level.Address.IsEmpty)
        {
            return RootDocument(identity, create) is { } document ? new(document, [], level.Nested) : null;
        }

        if (Key(parentKey ?? SemanticProjectionKey.EventSourceIdentity) is not { } parentIdentity)
        {
            return null;
        }

        return LocateChild(level, identity, parentIdentity);
    }

    Location? LocateChild(Level level, SemanticValue identity, SemanticValue parentIdentity)
    {
        var parentAddress = level.Address[..^1];
        var parent = parentAddress.IsEmpty
            ? FindRootParent(parentIdentity, out var count)
            : FindElementParent(parentAddress, parentIdentity, out count);

        if (count != 1 || parent is null)
        {
            if (count > 1)
            {
                Fail($"Projection '{projection.Name}' parent identity is ambiguous for a child event.");
            }

            return null;
        }

        var step = level.Address[^1];
        return parent with { Steps = [.. parent.Steps, new(step.Property, step.IdentifiedBy, identity) { Ordering = step.Ordering }], Nested = level.Nested };
    }

    Location? FindRootParent(SemanticValue identity, out int count)
    {
        Location? parent = null;
        count = 0;
        foreach (var document in _documents)
        {
            if (!document.Removed && SemanticValueRules.AreEqual(document.Key, identity))
            {
                parent = new(document, [], []);
                count++;
            }
        }

        return parent;
    }

    Location? FindElementParent(ImmutableArray<ChildStep> address, SemanticValue identity, out int count)
    {
        Location? parent = null;
        count = 0;
        foreach (var candidate in Elements(address))
        {
            if (SemanticValueRules.AreEqual(candidate.Steps[^1].Identity, identity))
            {
                parent = candidate;
                count++;
            }
        }

        return parent;
    }

    Document? FindRootDocument(SemanticValue key)
    {
        foreach (var document in _documents)
        {
            if (!document.Removed && SemanticValueRules.AreEqual(document.Key, key))
            {
                return document;
            }
        }

        return null;
    }

    Document? RootDocument(SemanticValue key, bool create)
    {
        var document = FindRootDocument(key);
        if (document is null && create)
        {
            // The instance key is the read model's identifier, as the document key is in Chronicle.
            // Collections start empty (Chronicle ProjectionFactory.CreateInitialState, ProjectionFactory.cs:329-340).
            var state = Seed(_readModel.Properties);
            var identifiers = _readModel.Properties.Where(property => property.IsIdentifier).ToArray();
            if (identifiers.Length == 1)
            {
                state[identifiers[0].Id] = key;
            }
            else
            {
                foreach (var part in SemanticKeyPartValues.Require(key, identifiers.Select(property => property.Id))) state[part.TargetProperty] = part.Value;
            }
            document = new(key, state);
            _documents.Add(document);
        }

        return document;
    }

    void Fail(string failure) => _failure ??= new(failure);

    Dictionary<SemanticId, SemanticValue> Seed(IEnumerable<SemanticProperty> properties) =>
        properties.Where(_ => _.Type.IsCollection).ToDictionary(_ => _.Id, _ => SemanticValue.Array([]));

    Dictionary<SemanticId, SemanticProperty> Properties(ImmutableArray<SemanticProperty> properties) => properties.ToDictionary(_ => _.Id);

    sealed class Document(SemanticValue key, Dictionary<SemanticId, SemanticValue> state)
    {
        public SemanticValue Key { get; } = key;

        public Dictionary<SemanticId, SemanticValue> State { get; } = state;

        public bool Removed { get; set; }

        public bool Touched { get; set; }
    }

    sealed record ElementStep(SemanticId Property, SemanticId IdentifiedBy, SemanticValue Identity)
    {
        public SemanticProjectionChildrenOrdering? Ordering { get; init; }
    }

    sealed record Location(Document Document, ImmutableArray<ElementStep> Steps, ImmutableArray<SemanticId> Nested);
}
