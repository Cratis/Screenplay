// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Indexing;

static class ReferenceKinds
{
    internal const string Coverage = "Explicit declaration references in source identifier/stream-id types, authored command and specification event source/stream routes, types, identity query sources, policies, processing purposes, commands, queries, screen data, forms, contribution points, outlet changes, hook slices, picker queries, screens a slot shows, specifications, projections, reducers, reactions, captures, constraints, seeds and concurrency event lists. Property queries cover command, current-generation event and read-model mapping paths, AutoMap, conditions, screen/form bindings and specification/example assignments and assertions, and seed event values. Opaque code naming a property is reported as opaque, not resolved. Not code, imports, slot names and outlet item ids (hide, before, after), which are local to the template that declares them, profile settings, external host registrations, arbitrary expression identifiers or external code contents; nested composite paths are incomplete evidence. Read models include projection output aliases and variants, not the projection builder's name when it produces a different view.";
    static readonly string[] _eventKinds = ["Event"];

    internal static IEnumerable<(string Name, string[] Kinds, string Role)> For(SyntaxNode node, SyntaxNode? owner = null) => node switch
    {
        QueryIdentitySourceSyntax value => [(value.Query, ["Query"], "identitySource")],
        QueryProvideSourceSyntax value => [(value.Query, ["Query"], "provideSource")],
        SliceSyntax value => EventDeclarations.In(value).Except(value.Events).Select(@event => (@event.Name, _eventKinds, "declares")),
        OperationSyntax value => [(value.Uses, ["System"], "uses")],
        StateMachineSyntax value => [(value.Follows, ["ReadModel"], "follows")],
        StateEntrySyntax { EntryKind: StateEntryKind.Send } value => [(value.Target, ["Command"], "entersSend")],
        StateEntrySyntax value => [(value.Target, ["Workflow"], "entersStart")],
        StateTransitionSyntax value => [(value.Event, _eventKinds, "transitionOn")],
        WorkflowSyntax value => [(value.Subject, ["ReadModel"], "workflowSubject")],
        WorkflowNodeSyntax value => WorkflowReferences(value),
        CommandStreamSyntax value => [(value.EventSource, ["EventSource"], "commandEventSource"), ($"{value.EventSource}.{value.Stream}", ["EventStream"], "commandStream")],
        SpecificationStreamSyntax value => [(value.EventSource, ["EventSource"], "specificationEventSource"), ($"{value.EventSource}.{value.Stream}", ["EventStream"], "specificationStream")],
        SpecificationOperationSyntax value => [(value.Operation, ["Operation"], "thenOperation")],
        SpecificationOperationFailureSyntax value => [(value.Operation, ["Operation"], "givenOperationFailure")],
        SpecificationCompensatedSyntax value => [(value.Operation, ["Operation"], "thenCompensated")],
        ProducesSyntax { InlineOperation: not null } value => [(value.Event, ["Operation"], "declares"), (value.Event, ["Event", "Operation"], "produces")],
        ProducesSyntax { InlineEvent: not null } value => [(value.Event, ["Event"], "declares"), (value.Event, ["Event", "Operation"], "produces")],
        ProducesSyntax value => [(value.Event, ["Event", "Operation"], "produces")],
        InvocationRefusalSyntax { Constraint: { } name } => [(name, ["Constraint"], "refusalConstraint")],
        SpecificationRedeliverySyntax value => [(value.EventType, ["Event"], "whenRedeliveredEvent"), (value.Reaction, ["Reaction"], "redeliveryReaction")],
        InvokesSyntax value => [(value.Command, ["Command"], "invokes")],
        ReadsSyntax value => [(value.ReadModel, ["ReadModel"], "reads")],
        ConcurrencySyntax value => value.EventTypes.Select(name => (name, _eventKinds, "concurrency")),
        PolicyReferenceSyntax value => [(value.Name, ["Policy"], "authorizes")],
        AudienceAvailabilityRequirementSyntax value => [(value.Audience, ["Audience"], "availableFor")],
        AvailabilityReferenceSyntax value => [(value.Availability, ["Availability"], "availableWith")],
        RehearsalGrantSyntax value => [(value.Audience, ["Audience"], "rehearsalGrants")],
        PurposeReferenceSyntax value => [(value.Name, ["Purpose"], "purpose")],
        SlicePlacementSyntax { Kind: SlicePlacementKind.Event } value => [(value.Name, _eventKinds, "shows")],
        SlicePlacementSyntax value => [(value.Name, ["ReadModel"], "shows")],
        TypeRefSyntax value when owner is IdentityDetailSyntax && !ConceptSyntax.PrimitiveTypes.Contains(value.Name, StringComparer.Ordinal) => [(value.Name, ["ReadModel", "Concept", "Type"], "identityDetailType")],
        TypeRefSyntax value when owner is ProvideSyntax && !ConceptSyntax.PrimitiveTypes.Contains(value.Name, StringComparer.Ordinal) => [(value.Name, ["ReadModel", "Concept", "Type"], "provideType")],
        TypeRefSyntax value when owner is QuerySyntax query && ReferenceEquals(query.ReturnType, value) && !ConceptSyntax.PrimitiveTypes.Contains(value.Name, StringComparer.Ordinal) => [(value.Name, ["ReadModel", "Concept", "Type"], "queryResult")],
        TypeRefSyntax when owner is ScreenNeedSyntax => [], // a need names a shape the screen infers or a top-level shape declares; either is valid
        TypeRefSyntax value when owner is ScreenSyntax && !ConceptSyntax.PrimitiveTypes.Contains(value.Name, StringComparer.Ordinal) => [(value.Name, ["ReadModel"], "dataReadModel")],
        TypeRefSyntax value when !ConceptSyntax.PrimitiveTypes.Contains(value.Name, StringComparer.Ordinal) => [(value.Name, ["Concept", "Type"], "type")],
        ScreenDataSyntax value => [(value.Query, ["Query"], "dataQuery")],
        UsesScreenSyntax value => [(value.Screen, ["Screen"], "usesScreen")],
        ScreenProvisionSyntax value => [(value.Query, ["Query"], "provisionQuery")],
        ContributionSyntax value => [(value.ContributionPoint, ["ContributionPoint"], "contributes")],
        ScreenActionSyntax value => [(value.Command, ["Command"], "action")],
        ScreenActionAlternativeSyntax value => [(value.Command, ["Command"], "actionAlternative")],
        ScreenActionOtherwiseSyntax { Command: { } command } => [(command, ["Command"], "actionOtherwise")],
        ScreenNavigateSyntax value => [(value.Screen, ["Screen"], "navigate")],
        OpenScreenDialogActionSyntax value => [(value.Screen, ["Screen"], "openScreenDialog")],
        ToolbarItemSyntax { Kind: ToolbarItemKind.ScreenDialog } value => [(value.Target, ["Screen"], "openScreenDialog")],
        ScreenShowSyntax value => [(value.Screen, ["Screen"], "show")],
        OutletSyntax { Kind: null } value => [(value.Name, ["ContributionPoint"], "changesOutlet")],
        ToolbarButtonSyntax { Slice: { } slice } => [(slice, ["Slice"], "hook")],
        FormFieldChoicesSyntax value => [(value.Query, ["Query"], "pickerQuery")],
        PropertyChoiceSyntax value => [(value.Query, ["Query"], "pickerQuery")],
        ScreenTemplateReferenceSyntax { Blueprint: null } value => [(value.Name, ["ScreenTemplate", "DialogTemplate"], "template")],
        FormSyntax value => [(value.For, ["Command"], "formCommand")],
        FormPopulateViaQuerySyntax value => [(value.Query, ["Query"], "populate")],
        SpecificationExampleSyntax value => [(value.Type, ["Event", "Command", "ReadModel"], "exampleType")],
        SpecificationCallerPersonaSyntax value => [(value.Name, ["Persona"], "givenCallerPersona")],
        SpecificationEventSyntax value => [(value.EventType, ["Event", "Example"], "specificationEvent")],
        SpecificationCommandSyntax value => [(value.CommandType, ["Command", "Example"], "whenCommand")],
        SpecificationInvocationSyntax value => [(value.Command, ["Command"], "thenInvokes")],
        SpecificationReadModelSyntax value => [(value.Name, ["ReadModel", "Example"], "specificationReadModel")],
        SpecificationAbsentReadModelSyntax value => [(value.Name, ["ReadModel"], "thenAbsentReadModel")],
        ReadModelSyntax { Sink: { } sink } => [(sink, ["Sink"], "sink")],
        GraphSyntax { Sink: { } sink } => [(sink, ["Sink"], "sink")],
        SpecificationQuerySyntax value => [(value.Query, ["Query"], "thenQuery")],
        CompositeKeySyntax value => [(value.Type, ["Type", "Concept"], "compositeKeyType")],
        EventSpecSyntax value => [(value.Event, ["Event"], "from")],
        JoinEventSyntax value => [(value.Event, ["Event"], "join")],
        ClearWithSyntax value => [(value.Event, ["Event"], "clear")],
        RemoveWithSyntax value => [(value.Event, ["Event"], "remove")],
        RemoveViaJoinSyntax value => [(value.Event, ["Event"], "removeViaJoin")],
        ProjectionEntersOnSyntax value => [(value.Event, ["Event"], "entersOn")],
        ProjectionSyntax value when !value.Blocks.OfType<ProjectionVariantSyntax>().Any() => [(value.ReadModel ?? value.Name, ["ReadModel"], "builds")],
        ProjectionVariantSyntax value => [(value.Name, ["ReadModel"], "buildsVariant")],
        ReducerSyntax value => [(value.ReadModel, ["ReadModel"], "builds")],
        ReducerRuleSyntax value => [(value.Event, ["Event"], "reduces")],
        NamedTriggerSourceSyntax value => [(value.Name, ["Event", "Trigger"], "trigger")],
        CaptureAppendSyntax value => [(value.Event, ["Event"], "appends")],
        IntervalConstraintSyntax value => [(value.Event, ["Event"], "interval")],
        UniqueEventConstraintSyntax value => [(value.Event, ["Event"], "uniqueEvent")],
        UniquePropertyConstraintSyntax value => [(value.Event, ["Event"], "uniqueProperty")],
        SeedEventSyntax value => [(value.Event, ["Event"], "seed")],
        _ => []
    };

    static IEnumerable<(string Name, string[] Kinds, string Role)> WorkflowReferences(WorkflowNodeSyntax node)
    {
        if (node.Event is not null) yield return (node.Event, _eventKinds, node.NodeKind == WorkflowNodeKind.Wait ? "workflowWait" : "workflowTrigger");
        if (node.StateMachine is not null) yield return (node.StateMachine, ["StateMachine"], "workflowTrigger");
        if (node.Command is not null) yield return (node.Command, ["Command"], "workflowAction");
        if (node.By is not null) yield return (node.By, ["Persona", "Policy"], "workflowApproval");
    }
}
