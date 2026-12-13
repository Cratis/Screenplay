// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Warns about statically inconsistent nominal reducer identities, not runtime identifier values.
/// </summary>
internal sealed class ReducerIdentityValidator
{
    readonly ConsistencyDeclarations _declarations;
    readonly ParserContext _context;
    readonly AuthoringIdentityDomains _domains;
    readonly ILookup<EventSyntax, AuthoringProducer> _producers;
    readonly EventSourceCatalog _catalog;

    ReducerIdentityValidator(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        _declarations = declarations;
        _context = context;
        _domains = new(application, declarations);
        _producers = AuthoringProducers.In(application, declarations).ToLookup<AuthoringProducer, EventSyntax>(producer => producer.Event, ReferenceEqualityComparer.Instance);
        _catalog = new(application);
    }

    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        if (!declarations.Slices.Any(entry => (entry.Slice.Reducers ?? []).Any()))
        {
            return;
        }

        new ReducerIdentityValidator(application, declarations, context).ValidateReducers();
    }

    static bool IsSingleKeyLookup(QuerySyntax query) =>
        !query.ReturnType.IsCollection && query.Performer is null && query.By is not null && !query.ByParts.Any();

    static bool HasMismatchedDomains(EventEvidence[] evidence)
    {
        var known = evidence.SelectMany(item => item.Domains.OfType<AuthoringIdentityDomain>()).Distinct().ToArray();
        return evidence.Length > 0 && evidence.All(item => item.Complete) && known.Length > 1;
    }

    void ValidateReducers()
    {
        foreach (var (slice, scope) in _declarations.Slices)
        {
            foreach (var reducer in slice.Reducers ?? [])
            {
                ValidateReducer(reducer, scope);
            }
        }
    }

    void ValidateReducer(ReducerSyntax reducer, DeclarationScope scope)
    {
        if (ReducerTarget(reducer, scope) is not { } target)
        {
            return;
        }

        if (reducer.From is { } filter && !ValidFilter(filter))
        {
            return;
        }

        var evidence = reducer.Rules.Select(rule => Evidence(rule, scope, reducer.From)).ToArray();
        if (HasMismatchedDomains(evidence))
        {
            WarnAboutMixedDomains(reducer, evidence);
            return;
        }

        ValidateQueries(target, reducer, evidence);
    }

    ReadModelSyntax? ReducerTarget(ReducerSyntax reducer, DeclarationScope scope)
    {
        if (ResolveReadModel(reducer.ReadModel, scope) is not { } target || _declarations.Event(reducer.ReadModel, scope) is not null)
        {
            return null;
        }

        if (ProjectionBuilds(target.Node) || _declarations.ViewKey(reducer.ReadModel, scope).Length > 1)
        {
            return null;
        }

        return target.Node;
    }

    bool ProjectionBuilds(ReadModelSyntax target) => _declarations.Slices.Any(entry => entry.Slice.Projections.Any(projection =>
        ResolveReadModel(projection.ReadModel ?? projection.Name, entry.Scope) is { } resolved && ReferenceEquals(resolved.Node, target)));

    (ReadModelSyntax Node, DeclarationScope Scope)? ResolveReadModel(string name, DeclarationScope scope) =>
        _declarations.Resolve(name, scope, owner => owner.ReadModels ?? [], model => model.Name);

    void WarnAboutMixedDomains(ReducerSyntax reducer, EventEvidence[] evidence)
    {
        var pairs = evidence.SelectMany(item => item.Domains.OfType<AuthoringIdentityDomain>().Select(domain => $"{item.Event}/{domain.Name}"))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        _context.Warning(
            DiagnosticCodes.ReducerIdentityMismatch,
            $"Reducer '{reducer.Name}' observes events with different event-source identity types: {string.Join(", ", pairs)}. They do not establish one shared instance identity. Use a projection with explicit property keys, or joins for related existing instances.",
            reducer.Location);
    }

    void ValidateQueries(ReadModelSyntax target, ReducerSyntax reducer, EventEvidence[] evidence)
    {
        foreach (var (slice, scope) in _declarations.Slices)
        {
            foreach (var query in slice.Queries.Where(IsSingleKeyLookup))
            {
                ValidateQuery(query, scope, target, reducer, evidence);
            }
        }
    }

    void ValidateQuery(QuerySyntax query, DeclarationScope queryScope, ReadModelSyntax target, ReducerSyntax reducer, EventEvidence[] evidence)
    {
        if (ResolveReadModel(query.ReturnType.Name, queryScope) is not { } queried || !ReferenceEquals(queried.Node, target))
        {
            return;
        }

        if (LookupDomain(query, queryScope, target, queried.Scope) is not { } queryDomain)
        {
            return;
        }

        var incompatible = evidence.FirstOrDefault(item => item.ConflictsWith(queryDomain));
        if (incompatible is null)
        {
            return;
        }

        var names = incompatible.Domains.OfType<AuthoringIdentityDomain>().Select(domain => domain.Name).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        _context.Warning(
            DiagnosticCodes.ReducerIdentityMismatch,
            $"Query '{query.Name}' looks up '{target.Name}' by '{query.By!.Name}' ({queryDomain.Name}), but reducer '{reducer.Name}' observes '{incompatible.Event}' with event-source identity {string.Join(", ", names)}. Reducer instances are keyed by each event's event-source id. Use a projection with a property key on each relevant 'from', or a join to update existing instances.",
            query.Location);
    }

    AuthoringIdentityDomain? LookupDomain(QuerySyntax query, DeclarationScope queryScope, ReadModelSyntax model, DeclarationScope modelScope)
    {
        var by = query.By!;
        var key = _declarations.ViewKey(query.ReturnType.Name, queryScope);
        var properties = model.Properties.Where(property => property.Name == by.Name).ToArray();
        var domain = _domains.Resolve(by.Type, queryScope);
        if (domain is null or { Kind: AuthoringIdentityDomainKind.Composite })
        {
            return null;
        }

        if (key is not [var keyProperty] || keyProperty.Name != by.Name || properties is not [var property])
        {
            return null;
        }

        return _domains.Resolve(property.Type, modelScope) == domain ? domain : null;
    }

    EventEvidence Evidence(ReducerRuleSyntax rule, DeclarationScope scope, ObserverFilterSyntax? filter)
    {
        if (_declarations.Event(rule.Event, scope) is not { } @event)
        {
            return new(rule.Event, [null]);
        }

        var all = _producers[@event].ToArray();
        if (all.Length == 0)
        {
            return new(rule.Event, [null]);
        }

        var feasible = all.Where(producer => Feasible(producer, filter));
        return new(rule.Event, [.. feasible.Select(producer => KnownProducerDomain(producer, filter))]);
    }

    AuthoringIdentityDomain? KnownProducerDomain(AuthoringProducer producer, ObserverFilterSyntax? filter) =>
        (filter is null || producer.RouteKnown) && ValidRoute(producer.Route) ? _domains.Resolve(producer.IdentityType, producer.Scope) : null;

    bool ValidFilter(ObserverFilterSyntax filter) =>
        (filter.Stream is null ? _catalog.Resolve(filter.EventSource) : _catalog.Resolve(filter.EventSource, filter.Stream)).Kind == EventSourceResolutionKind.Unique;

    bool ValidRoute(CommandStreamSyntax? route) => route is null ||
        (route.PropertyCandidate is null && _catalog.Resolve(route.EventSource, route.Stream).Kind == EventSourceResolutionKind.Unique);

    bool Feasible(AuthoringProducer producer, ObserverFilterSyntax? filter)
    {
        if (filter is null || !producer.RouteKnown || !ValidRoute(producer.Route))
        {
            return true;
        }

        return producer.Route is { } route && route.EventSource == filter.EventSource && (filter.Stream is null || route.Stream == filter.Stream);
    }

    sealed record EventEvidence(string Event, AuthoringIdentityDomain?[] Domains)
    {
        internal bool Complete => Domains.All(domain => domain is not null);

        internal bool ConflictsWith(AuthoringIdentityDomain domain) =>
            Complete && Domains.Length > 0 && Domains.All(candidate => candidate != domain);
    }
}
