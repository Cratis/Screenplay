// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Dependencies;

/// <summary>
/// Collects explicit slice references without resolving names or interpreting code and expressions.
/// </summary>
/// <param name="readModel"></param>
internal sealed class SliceReferences(string? readModel = null) : ScreenplaySyntaxWalker
{
    internal static readonly IReadOnlyDictionary<string, string?> Classifications = new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["from"] = "usesFactsFrom",
        ["join"] = "usesFactsFrom",
        ["remove"] = "usesFactsFrom",
        ["removeViaJoin"] = "usesFactsFrom",
        ["clear"] = "usesFactsFrom",
        ["entersOn"] = "usesFactsFrom",
        ["reduces"] = "usesFactsFrom",
        ["uniqueEvent"] = "usesFactsFrom",
        ["interval"] = "usesFactsFrom",
        ["uniqueProperty"] = "usesFactsFrom",
        ["concurrency"] = "usesFactsFrom",
        ["trigger"] = "reactsTo",
        ["reads"] = "decidesFrom",
        ["invokes"] = "asks",
        ["action"] = "asks",
        ["actionAlternative"] = "asks",
        ["actionOtherwise"] = "asks",
        ["formCommand"] = "asks",
        ["dataQuery"] = "shows",
        ["searchQuery"] = "shows",
        ["populate"] = "shows",
        ["navigate"] = "shows",
        ["whenRedeliveredEvent"] = "verifiedWith",
        ["redeliveryReaction"] = "verifiedWith",
        ["refusalConstraint"] = null,
        ["refusalProduces"] = null,
        ["specificationEvent"] = "verifiedWith",
        ["givenEvent"] = "verifiedWith",
        ["whenAppendedEvent"] = "verifiedWith",
        ["thenEvent"] = "verifiedWith",
        ["whenCommand"] = "verifiedWith",
        ["thenInvokes"] = "verifiedWith",
        ["declares"] = null,
        ["uses"] = null,
        ["commandEventSource"] = null,
        ["commandStream"] = null,
        ["specificationEventSource"] = null,
        ["specificationStream"] = null,
        ["thenOperation"] = null,
        ["givenOperationFailure"] = null,
        ["thenCompensated"] = null,
        ["produces"] = null,
        ["authorizes"] = null,
        ["givenCallerPersona"] = null,
        ["purpose"] = null,
        ["queryResult"] = null,
        ["identitySource"] = null,
        ["identityDetailType"] = null,
        ["provideSource"] = null,
        ["provideType"] = null,
        ["sink"] = null,
        ["availableFor"] = null,
        ["rehearsalGrants"] = null,
        ["availableWith"] = null,

        // A slice placement ('shows event|readmodel') draws a linked copy on the timeline: presentation, not a dependency.
        ["shows"] = null,
        ["dataReadModel"] = null,
        ["type"] = null,
        ["exampleType"] = null,
        ["contributes"] = null,
        ["template"] = null,
        ["specificationReadModel"] = null,

        // Placement is screen composition, like contributions and templates: what a hook, an outlet change, a picker or a
        // slot's 'show' names is found by find-references, not drawn as a slice dependency.
        ["hook"] = null,
        ["changesOutlet"] = null,
        ["pickerQuery"] = null,
        ["show"] = null,

        // Adopting a free screen, providing its data, and opening a screen as a dialog are screen composition too.
        ["openScreenDialog"] = null,
        ["usesScreen"] = null,
        ["provisionQuery"] = null,
        ["thenAbsentReadModel"] = null,
        ["thenReadModel"] = null,
        ["givenReadModel"] = null,
        ["thenQuery"] = null,
        ["compositeKeyType"] = null,
        ["builds"] = null,
        ["buildsVariant"] = null,
        ["appends"] = null,
        ["seed"] = null,

        // State machines and workflows are top-level declarations owned by no slice, module or feature, so what they name adds no slice dependency.
        ["follows"] = null,
        ["entersSend"] = null,
        ["entersStart"] = null,
        ["transitionOn"] = null,
        ["workflowSubject"] = null,
        ["workflowWait"] = null,
        ["workflowTrigger"] = null,
        ["workflowAction"] = null,
        ["workflowApproval"] = null,

        // A consumed public event is produced by another application, so it has no producing slice to depend on here.
        ["sourceEvent"] = null
    };
    readonly List<SliceReference> _references = [];
    readonly List<(string Kind, string Name)> _shared = [];
    SpecificationSyntax? _specification;
    bool _projection;

    // Stable ties preserve the timeline diagnostic's original reference order.
    // Graph evidence applies its own complete deterministic ordering after resolution.
    internal IReadOnlyList<SliceReference> References => [.. _references.OrderBy(reference => reference.Location.Line).ThenBy(reference => reference.Location.Column)];

    /// <inheritdoc/>
    public override void VisitProjection(ProjectionSyntax syntax)
    {
        if (readModel is not null)
        {
            var variants = Variants(syntax.Blocks).ToArray();
            if (variants.Length == 0 ? !Matches(syntax.ReadModel ?? syntax.Name) : !variants.Any(variant => Matches(variant.Name))) return;
        }

        _projection = true;
        base.VisitProjection(syntax);
        _projection = false;
    }

    /// <inheritdoc/>
    public override void VisitSpecification(SpecificationSyntax syntax)
    {
        _specification = syntax;
        base.VisitSpecification(syntax);
        _specification = null;
    }

    /// <inheritdoc/>
    public override void VisitCaptureSource(CaptureSourceSyntax syntax)
    {
        foreach (var consumed in CaptureEventsSource.Events(syntax)) _references.Add(Reference(consumed.Value, "Event", "sourceEvent", consumed));
        base.VisitCaptureSource(syntax);
    }

    /// <inheritdoc/>
    public override void VisitNode(SyntaxNode node)
    {
        if (node is TypeRefSyntax type && !ConceptSyntax.PrimitiveTypes.Contains(type.Name, StringComparer.Ordinal)) _shared.Add(("type", type.Name));
        if (node is PolicyReferenceSyntax policy) _shared.Add(("policy", policy.Name));
        var reference = node switch
        {
            EventSpecSyntax value => Reference(value.Event, "Event", "from", node),
            JoinEventSyntax value => Reference(value.Event, "Event", "join", node),
            RemoveWithSyntax value => Reference(value.Event, "Event", "remove", node),
            RemoveViaJoinSyntax value => Reference(value.Event, "Event", "removeViaJoin", node),
            ClearWithSyntax value => Reference(value.Event, "Event", "clear", node),
            ProjectionEntersOnSyntax value => Reference(value.Event, "Event", "entersOn", node),
            ReducerRuleSyntax value => Reference(value.Event, "Event", "reduces", node),
            IntervalConstraintSyntax value => Reference(value.Event, "Event", "interval", node),
            UniqueEventConstraintSyntax value => Reference(value.Event, "Event", "uniqueEvent", node),
            UniquePropertyConstraintSyntax value => Reference(value.Event, "Event", "uniqueProperty", node),
            NamedTriggerSourceSyntax value => Reference(value.Name, "Event", "trigger", node),
            ReadsSyntax value => Reference(value.ReadModel, "ReadModel", "reads", node),
            InvokesSyntax value => Reference(value.Command, "Command", "invokes", node),
            ScreenActionSyntax value => Reference(value.Command, "Command", "action", node),
            ScreenActionAlternativeSyntax value => Reference(value.Command, "Command", "actionAlternative", node),
            ScreenActionOtherwiseSyntax { Command: { } command } => Reference(command, "Command", "actionOtherwise", node),
            FormSyntax value => Reference(value.For, "Command", "formCommand", node),
            ScreenTableSearchSyntax value => Reference(value.Query, "Query", "searchQuery", node),
            ScreenDataSyntax value => Reference(value.Query, "Query", "dataQuery", node),
            FormPopulateViaQuerySyntax value => Reference(value.Query, "Query", "populate", node),
            ScreenNavigateSyntax value => Reference(value.Screen, "Screen", "navigate", node),
            SpecificationEventSyntax value => Reference(value.EventType, "Event", EventRole(node), node),
            SpecificationCommandSyntax value => Reference(value.CommandType, "Command", "whenCommand", node),
            SpecificationInvocationSyntax value => Reference(value.Command, "Command", "thenInvokes", node),
            _ => null
        };
        if (reference is not null) _references.Add(reference);
        if (node is SpecificationRedeliverySyntax redelivery)
        {
            _references.Add(Reference(redelivery.EventType, "Event", "whenRedeliveredEvent", node));
            _references.Add(Reference(redelivery.Reaction, "Reaction", "redeliveryReaction", node));
        }
        if (node is ConcurrencySyntax concurrency)
        {
            _references.AddRange(concurrency.EventTypes.Select(name => Reference(name, "Event", "concurrency", node)));
        }
    }

    internal static IReadOnlyList<SliceReference> In(SliceSyntax slice) => In(slice, out _);

    internal static IReadOnlyList<SliceReference> In(SliceSyntax slice, out IReadOnlyList<(string Kind, string Name)> shared)
    {
        var collector = new SliceReferences();
        collector.VisitSlice(slice);
        shared = collector._shared;

        return collector.References;
    }

    internal static IReadOnlyList<SliceReference> BuildingReadModel(SliceSyntax slice, string readModel)
    {
        var collector = new SliceReferences(readModel);
        foreach (var projection in slice.Projections) collector.VisitProjection(projection);
        foreach (var reducer in (slice.Reducers ?? []).Where(reducer => collector.Matches(reducer.ReadModel))) collector.VisitReducer(reducer);

        return collector.References;
    }

    static IEnumerable<ProjectionVariantSyntax> Variants(IEnumerable<ProjectionBlockSyntax> blocks) => blocks.SelectMany(block => block switch
    {
        ProjectionVariantSyntax variant => new[] { variant }.Concat(Variants(variant.Blocks)),
        ChildrenSyntax children => Variants(children.Blocks),
        NestedSyntax nested => Variants(nested.Blocks),
        _ => []
    });

    bool Matches(string name) => string.Equals(name, readModel, StringComparison.OrdinalIgnoreCase);

    string EventRole(SyntaxNode node)
    {
        if (_specification?.Given.Any(item => ReferenceEquals(item, node)) == true) return "givenEvent";

        return ReferenceEquals(_specification?.WhenAppended, node) ? "whenAppendedEvent" : "thenEvent";
    }

    SliceReference Reference(string name, string targetKind, string role, SyntaxNode node) =>
        new(name, targetKind, Classifications[role]!, role, node.Location, _projection || role == "trigger" || role == "reads" || role == "reduces");
}

internal sealed record SliceReference(string Name, string TargetKind, string Kind, string Role, SourceLocation Location, bool Timeline);
