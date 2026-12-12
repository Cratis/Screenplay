// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Workspaces;

enum WorkspaceReferenceDomain
{
    Type,
    Event,
    Command,
    View,
    Query,
    QueryFilter,
    Screen,
    DialogTemplate,
    Policy,
    Persona,
    Trigger,
    Property,
    Operation,
    System,
    Ability,
    EventSource,
    EventStream,
    EventStreamIdPart,
    Fixture,
    Reaction,
    Constraint,
    Container,
    SpecificationParameter,
    StateMachine,
    Workflow,
    Sink,
    Secret,
    Slice,
    Audience,
    Availability,
    Rehearsal
}

sealed record WorkspaceReferenceMember(WorkspaceSyntaxEntry Entry, string Member, int? Index, string Text, WorkspaceReferenceDomain Domain, string? Owner = null)
{
    internal string Path => $"{Entry.Handle.Path}/{Member}{(Index is { } index ? $"/{index}" : string.Empty)}";
    internal string Key => $"{Entry.Handle.Document}:{Path}";
}

static class WorkspaceReferenceMembers
{
    /// <summary>
    /// Enumerates typed references in syntax and member order.
    /// </summary>
    /// <param name="index">The indexed workspace syntax.</param>
    /// <returns>The reference occurrences.</returns>
    internal static IEnumerable<WorkspaceReferenceMember> All(WorkspaceSyntaxIndex index)
    {
        foreach (var entry in index.Entries)
        {
            foreach (var member in Members(entry, index))
            {
                foreach (var reference in ReadMember(entry, index, member))
                {
                    yield return reference;
                }
            }
        }
    }

    internal static string? StreamPartOwner(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        var route = entry.Parent is { } parent ? index.Find(parent)?.Node : null;
        var names = route switch
        {
            CommandStreamSyntax command => (command.EventSource, command.Stream),
            SpecificationStreamSyntax specification => (specification.EventSource, specification.Stream),
            _ => (string.Empty, string.Empty)
        };
        var sources = index.Entries.Where(candidate => candidate.Node is EventSourceSyntax source && source.Name == names.Item1).ToArray();
        if (sources.Length != 1) return null;
        var streams = index.Entries.Where(candidate => candidate.Parent == sources[0].Handle && candidate.Node is EventStreamSyntax stream && stream.Name == names.Item2).ToArray();
        return streams.Length == 1 ? WorkspaceReferenceBindings.Key(streams[0]) : null;
    }

    internal static string? TableOwner(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        for (var current = entry; current is not null; current = current.Parent is { } parent ? index.Find(parent) : null)
        {
            if (current.Node is SpecificationSyntax) return WorkspaceReferenceBindings.Key(current);
        }

        return null;
    }

    /// <summary>
    /// Enumerates move-only interaction operands, binding parameters at their uses site rather than at their declaration.
    /// </summary>
    /// <param name="index">The indexed workspace syntax.</param>
    /// <returns>The direct operands followed by the bound arguments.</returns>
    /// <exception cref="InvalidWorkspaceAuthoring">An argument has multiple target domains.</exception>
    internal static IEnumerable<WorkspaceReferenceMember> Interactions(WorkspaceSyntaxIndex index)
    {
        var parameters = new Dictionary<(string Behavior, string Parameter), HashSet<WorkspaceReferenceDomain>>();
        foreach (var operand in DirectInteractionOperands(index, parameters))
        {
            yield return operand;
        }

        foreach (var entry in index.Entries.Where(entry => entry.Node is BehaviorArgumentSyntax))
        {
            var argument = (BehaviorArgumentSyntax)entry.Node;
            var uses = Parents(entry, index).Select(parent => parent.Node).OfType<UsesBehaviorSyntax>().First();
            if (!parameters.TryGetValue((uses.Behavior, argument.Name), out var domains)) continue;
            if (domains.Count != 1) throw new InvalidWorkspaceAuthoring($"Interaction argument '{uses.Behavior}.{argument.Name}' at '{entry.Handle}' has multiple target domains; its move continuity cannot be proven.");
            yield return new(entry, "value", null, argument.Value, domains.Single());
        }
    }

    internal static IEnumerable<WorkspaceSyntaxEntry> Parents(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        while (entry.Parent is { } handle && index.Find(handle) is { } parent)
        {
            yield return parent;
            entry = parent;
        }
    }

    /// <summary>
    /// Gets the typed reference members of a syntax entry.
    /// </summary>
    /// <param name="entry">The syntax entry to classify.</param>
    /// <param name="index">The indexed workspace syntax.</param>
    /// <returns>The member names and their target domains.</returns>
    internal static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)> Members(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        var parent = entry.Parent is { } handle ? index.Find(handle) : null;
        if (IsOperationProduction(entry, parent, index))
            return [("event", WorkspaceReferenceDomain.Operation)];

        if (IsCaptureSourceEvent(entry.Node, parent?.Node))
            return [("value", WorkspaceReferenceDomain.Event)];

        if (entry.Node is WorkflowNodeSyntax { By: { } by })
        {
            var domain = index.Entries.Any(candidate => candidate.Node is PersonaSyntax persona && persona.Name == by) ? WorkspaceReferenceDomain.Persona : WorkspaceReferenceDomain.Policy;
            return EventMembers(entry.Node).Concat(OtherMembers(entry, index)).Append(("by", domain));
        }

        return EventMembers(entry.Node).Concat(OtherMembers(entry, index));
    }

    static IEnumerable<WorkspaceReferenceMember> ReadMember(
        WorkspaceSyntaxEntry entry,
        WorkspaceSyntaxIndex index,
        (string Member, WorkspaceReferenceDomain Domain) member)
    {
        var property = entry.Node.GetType().GetProperty(char.ToUpperInvariant(member.Member[0]) + member.Member[1..])!;
        var value = property.GetValue(entry.Node);
        if (value is string text && text.Length > 0)
        {
            return ReadScalarMember(entry, index, member, text) is { } reference ? [reference] : [];
        }

        return value is IEnumerable values and not string ? ReadIndexedMembers(entry, member, values) : [];
    }

    static WorkspaceReferenceMember? ReadScalarMember(
        WorkspaceSyntaxEntry entry,
        WorkspaceSyntaxIndex index,
        (string Member, WorkspaceReferenceDomain Domain) member,
        string text)
    {
        if (IsBehaviorParameter(entry, index, text)) return null;
        var owner = ScalarOwner(entry, index, member.Domain);
        if ((member.Domain != WorkspaceReferenceDomain.Property && entry.Node is not ScreenDataFilterSyntax) || owner is not null)
        {
            return new(entry, member.Member, null, text, member.Domain, owner);
        }

        return null;
    }

    static string? ScalarOwner(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index, WorkspaceReferenceDomain domain) => domain switch
    {
        WorkspaceReferenceDomain.EventStreamIdPart => StreamPartOwner(entry, index),
        WorkspaceReferenceDomain.QueryFilter => QueryFilterOwner(entry, index),
        WorkspaceReferenceDomain.Property => WorkspaceStructuredReferences.Owner(entry, index),
        WorkspaceReferenceDomain.SpecificationParameter => TableOwner(entry, index),
        WorkspaceReferenceDomain.EventStream when entry.Node is CommandStreamSyntax route => route.EventSource,
        WorkspaceReferenceDomain.EventStream when entry.Node is SpecificationStreamSyntax route => route.EventSource,
        WorkspaceReferenceDomain.EventStream when entry.Node is ObserverFilterSyntax filter => filter.EventSource,
        _ => null
    };

    static IEnumerable<WorkspaceReferenceMember> ReadIndexedMembers(
        WorkspaceSyntaxEntry entry,
        (string Member, WorkspaceReferenceDomain Domain) member,
        IEnumerable values)
    {
        var position = 0;
        foreach (var item in values)
        {
            if (item is string name)
            {
                yield return new(entry, member.Member, position, name, member.Domain);
            }

            position++;
        }
    }

    static IEnumerable<WorkspaceReferenceMember> DirectInteractionOperands(
        WorkspaceSyntaxIndex index,
        Dictionary<(string Behavior, string Parameter), HashSet<WorkspaceReferenceDomain>> parameters)
    {
        foreach (var entry in index.Entries)
        {
            var operand = InteractionOperand(entry);
            if (operand is null || RecordBehaviorParameter(operand, index, parameters)) continue;
            yield return operand;
        }
    }

    static WorkspaceReferenceMember? InteractionOperand(WorkspaceSyntaxEntry entry) => entry.Node switch
    {
        ExecuteCommandActionSyntax execute => new(entry, "command", null, execute.Command, WorkspaceReferenceDomain.Command),
        NavigateActionSyntax navigate => new(entry, "screen", null, navigate.Screen, WorkspaceReferenceDomain.Screen),
        RefreshQueryActionSyntax refresh => new(entry, "query", null, refresh.Query, WorkspaceReferenceDomain.Query),
        _ => null
    };

    static bool RecordBehaviorParameter(
        WorkspaceReferenceMember operand,
        WorkspaceSyntaxIndex index,
        Dictionary<(string Behavior, string Parameter), HashSet<WorkspaceReferenceDomain>> parameters)
    {
        var behavior = Parents(operand.Entry, index).Select(parent => parent.Node).OfType<BehaviorSyntax>().FirstOrDefault();
        if (behavior?.Name is { } name && behavior.Parameters.Any(parameter => parameter.Name == operand.Text))
        {
            var key = (name, operand.Text);
            if (!parameters.TryGetValue(key, out var domains)) parameters[key] = domains = [];
            domains.Add(operand.Domain);
            return true;
        }

        return false;
    }

    static bool IsOperationProduction(WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry? parent, WorkspaceSyntaxIndex index) =>
        entry.Node is ProducesSyntax production && parent?.Node is not InvocationRefusalSyntax && index.OwningSlice(entry) is { } slice && !index.Productions.IsEventProduction(production, slice);

    // 'from <Event>' inside 'source events' consumes an event; the same setting name under other sources is opaque.
    static bool IsCaptureSourceEvent(SyntaxNode node, SyntaxNode? parent) =>
        node is CaptureSourceSettingSyntax setting && setting.Name == CaptureEventsSource.FromSetting && parent is CaptureSourceSyntax source && CaptureEventsSource.IsEvents(source);

    static string? QueryFilterOwner(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        if (entry.Node is PathExpressionSyntax && Parents(entry, index).FirstOrDefault(ancestor => ancestor.Node is QuerySyntax) is { } query)
            return WorkspaceReferenceBindings.Key(query);

        if (entry.Node is ScreenTableSearchSyntax search)
            return WorkspaceReferenceBindings.ResolveQuery(search.Query, entry, index) is { } target ? WorkspaceReferenceBindings.Key(target) : null;

        if (entry.Node is ScreenDataFilterSyntax filter && entry.Parent is { } parent && index.Find(parent) is { Node: ScreenDataSyntax data } source)
        {
            return ScreenDataFilterOwner(filter, data, source, index);
        }

        return MatchingArgumentQuery(entry, index) is { } owner ? WorkspaceReferenceBindings.Key(owner) : null;
    }

    static string? ScreenDataFilterOwner(ScreenDataFilterSyntax filter, ScreenDataSyntax data, WorkspaceSyntaxEntry source, WorkspaceSyntaxIndex index)
    {
        var queryOwner = WorkspaceReferenceBindings.ResolveQuery(data.Query, source, index);
        return queryOwner?.Node is QuerySyntax syntax && syntax.Filters.Any(parameter => parameter.Name == filter.Argument && parameter.Matching is not null)
            ? WorkspaceReferenceBindings.Key(queryOwner) : null;
    }

    static WorkspaceSyntaxEntry? MatchingArgumentQuery(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        if (entry.Node is not PropertyMappingSyntax mapping || QueryArgumentOwner(entry, index) is not { } name) return null;
        var query = WorkspaceReferenceBindings.ResolveQuery(name, entry, index);
        return query?.Node is QuerySyntax syntax && syntax.Filters.Any(filter => filter.Name == mapping.Property && filter.Matching is not null) ? query : null;
    }

    static string? QueryArgumentOwner(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) => entry.Member == "arguments" && entry.Parent is { } parent
        ? index.Find(parent)?.Node switch
        {
            SpecificationWhenQuerySyntax whenQuery => whenQuery.Query,
            SpecificationQuerySyntax thenQuery => thenQuery.Query,
            _ => null
        }
        : null;

    // The event-name catalog shared by repair consumer detection, rename and reference validation.
    // The syntax index recursively visits additional constraint rules, projection children/nested/variants,
    // reaction productions, capture appends, specification occurrences and screen/behavior interactions.
    // Policies have no typed event member; their code/files (like imports) go through WorkspaceOpaqueText.
    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)> EventMembers(SyntaxNode node) =>
        TimelineEventMembers(node) ?? LifecycleMembers(node);

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)>? TimelineEventMembers(SyntaxNode node) => node switch
    {
        IntervalConstraintSyntax or UniquePropertyConstraintSyntax or UniqueEventConstraintSyntax => [("event", WorkspaceReferenceDomain.Event), ("releasedBy", WorkspaceReferenceDomain.Event)],
        ConstraintSyntax => [("releasedBy", WorkspaceReferenceDomain.Event)],
        ProducesSyntax or SeedEventSyntax or EventSpecSyntax or JoinEventSyntax or ClearWithSyntax or RemoveWithSyntax or
            RemoveViaJoinSyntax or ProjectionEntersOnSyntax or CaptureAppendSyntax or ReducerRuleSyntax => [("event", WorkspaceReferenceDomain.Event)],
        SpecificationEventSyntax => [("eventType", WorkspaceReferenceDomain.Fixture)],
        SpecificationRedeliverySyntax => [("eventType", WorkspaceReferenceDomain.Event)],
        EventInteractionTriggerSyntax => [("eventName", WorkspaceReferenceDomain.Event)],
        ConcurrencySyntax => [("eventTypes", WorkspaceReferenceDomain.Event)],
        SlicePlacementSyntax { Kind: SlicePlacementKind.Event } => [("name", WorkspaceReferenceDomain.Event)],
        NamedTriggerSourceSyntax => [("name", WorkspaceReferenceDomain.Trigger)],
        _ => null
    };

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)> LifecycleMembers(SyntaxNode node) => node switch
    {
        StateTransitionSyntax => [("event", WorkspaceReferenceDomain.Event)],
        StateMachineSyntax => [("follows", WorkspaceReferenceDomain.View)],
        WorkflowSyntax => [("subject", WorkspaceReferenceDomain.View)],
        StateEntrySyntax { EntryKind: StateEntryKind.Send } => [("target", WorkspaceReferenceDomain.Command)],
        StateEntrySyntax => [("target", WorkspaceReferenceDomain.Workflow)],
        LifecycleExpectationSyntax { Expectation: LifecycleExpectationKind.Sends } => [("target", WorkspaceReferenceDomain.Command)],
        LifecycleExpectationSyntax { Expectation: LifecycleExpectationKind.Starts } => [("target", WorkspaceReferenceDomain.Workflow)],
        WorkflowNodeSyntax workflowNode => WorkflowMembers(workflowNode),
        _ => []
    };

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)> WorkflowMembers(WorkflowNodeSyntax node)
    {
        if (node.Event is not null) yield return ("event", WorkspaceReferenceDomain.Event);
        if (node.Command is not null) yield return ("command", WorkspaceReferenceDomain.Command);
        if (node.StateMachine is not null) yield return ("stateMachine", WorkspaceReferenceDomain.StateMachine);
    }

    static bool IsBehaviorParameter(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index, string text)
    {
        if (entry.Node is not InteractionActionSyntax) return false;
        for (var parent = entry.Parent; parent is not null; parent = index.Find(parent)?.Parent)
        {
            if (index.Find(parent)?.Node is BehaviorSyntax { Name: not null } behavior)
            {
                return behavior.Parameters.Any(parameter => parameter.Name == text);
            }
        }

        return false;
    }

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)> OtherMembers(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) =>
        FixtureMembers(entry, index) ?? RouteMembers(entry.Node) ?? TypeMembers(entry, index) ?? ViewMembers(entry.Node) ?? InteractionMembers(entry.Node) ?? AccessMembers(entry.Node) ?? [];

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)>? FixtureMembers(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) => entry.Node switch
    {
        QueryIdentitySourceSyntax => [("query", WorkspaceReferenceDomain.Query)],
        CaseValueExpressionSyntax => [("parameter", WorkspaceReferenceDomain.SpecificationParameter)],
        PropertyMappingSyntax when entry.Member == "streamIdParts" && entry.Parent is { } routeParent && index.Find(routeParent)?.Node is CommandStreamSyntax or SpecificationStreamSyntax => [("property", WorkspaceReferenceDomain.EventStreamIdPart)],
        PropertyMappingSyntax when entry.Parent is { } caseParent && index.Find(caseParent)?.Node is SpecificationCaseSyntax => [("property", WorkspaceReferenceDomain.SpecificationParameter)],
        _ => null
    };

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)>? RouteMembers(SyntaxNode node) => node switch
    {
        DependsOnSyntax => [("target", WorkspaceReferenceDomain.Container)],
        SpecificationStreamSyntax => [("eventSource", WorkspaceReferenceDomain.EventSource), ("stream", WorkspaceReferenceDomain.EventStream)],
        ObserverFilterSyntax => [("eventSource", WorkspaceReferenceDomain.EventSource), ("stream", WorkspaceReferenceDomain.EventStream)],
        CommandStreamSyntax { PropertyCandidate: null } => [("eventSource", WorkspaceReferenceDomain.EventSource), ("stream", WorkspaceReferenceDomain.EventStream)],
        OperationSyntax => [("uses", WorkspaceReferenceDomain.System)],
        InvocationRefusalSyntax => [("constraint", WorkspaceReferenceDomain.Constraint)],
        SpecificationRedeliverySyntax => [("reaction", WorkspaceReferenceDomain.Reaction)],
        _ => null
    };

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)>? TypeMembers(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) => entry.Node switch
    {
        ObjectMemberSyntax => [("name", WorkspaceReferenceDomain.Property)],
        PropertyMappingSyntax when MatchingArgumentQuery(entry, index) is not null
            => [("property", WorkspaceReferenceDomain.QueryFilter)],
        PropertyMappingSyntax => [("property", WorkspaceReferenceDomain.Property)],
        PathExpressionSyntax when Parents(entry, index).Any(ancestor => ancestor.Node is QueryParameterSyntax { Matching: not null }) && entry.Member == "right"
            => [("path", WorkspaceReferenceDomain.QueryFilter)],
        TypeRefSyntax when entry.Parent is { } needParent && index.Find(needParent)?.Node is ScreenNeedSyntax => [],
        TypeRefSyntax => [("name", TypeDomain(entry, index))],
        CompositeKeySyntax => [("type", WorkspaceReferenceDomain.Type)],
        SpecificationExampleSyntax => [("type", WorkspaceReferenceDomain.Fixture)],
        SpecificationCommandSyntax => [("commandType", WorkspaceReferenceDomain.Fixture)],
        _ => null
    };

    static WorkspaceReferenceDomain TypeDomain(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) =>
        entry.Parent is { } parent && index.Find(parent)?.Node is QuerySyntax or ScreenDataSyntax or IdentityDetailSyntax { Source: QueryIdentitySourceSyntax }
            ? WorkspaceReferenceDomain.View : WorkspaceReferenceDomain.Type;

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)>? ViewMembers(SyntaxNode node) => node switch
    {
        ReadsSyntax or ProjectionSyntax or ReducerSyntax => [("readModel", WorkspaceReferenceDomain.View)],
        SpecificationReadModelSyntax => [("name", WorkspaceReferenceDomain.Fixture)],
        SpecificationAbsentReadModelSyntax => [("name", WorkspaceReferenceDomain.View)],
        SlicePlacementSyntax { Kind: SlicePlacementKind.ReadModel } => [("name", WorkspaceReferenceDomain.View)],
        ReadModelSyntax or GraphSyntax => [("sink", WorkspaceReferenceDomain.Sink)],
        SystemSettingSyntax => [("secret", WorkspaceReferenceDomain.Secret), ("rehearsal", WorkspaceReferenceDomain.Rehearsal)],
        ScreenTableSearchSyntax => [("query", WorkspaceReferenceDomain.Query), ("parameter", WorkspaceReferenceDomain.QueryFilter)],
        ScreenDataFilterSyntax => [("argument", WorkspaceReferenceDomain.QueryFilter)],
        ScreenDataSyntax or FormPopulateViaQuerySyntax or SpecificationQuerySyntax or SpecificationWhenQuerySyntax => [("query", WorkspaceReferenceDomain.Query)],
        _ => null
    };

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)>? InteractionMembers(SyntaxNode node) => node switch
    {
        ScreenNavigateSyntax or NavigateActionSyntax => [("screen", WorkspaceReferenceDomain.Screen)],
        OpenDialogActionSyntax => [("dialogTemplate", WorkspaceReferenceDomain.DialogTemplate)],
        RefreshQueryActionSyntax => [("query", WorkspaceReferenceDomain.Query)],
        RaiseTriggerActionSyntax => [("trigger", WorkspaceReferenceDomain.Trigger)],
        _ => null
    };

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)>? AccessMembers(SyntaxNode node) => node switch
    {
        InvokesSyntax { IsAbility: true } => [("command", WorkspaceReferenceDomain.Ability)],
        InvokesSyntax or SpecificationInvocationSyntax or ScreenActionSyntax or ScreenActionAlternativeSyntax or ScreenActionOtherwiseSyntax or ExecuteCommandActionSyntax => [("command", WorkspaceReferenceDomain.Command)],
        FormSyntax => [("for", WorkspaceReferenceDomain.Command)],
        _ => AuthorizationMembers(node)
    };

    static WorkspaceReferenceDomain StorylineDomain(StorylineElementKind kind) => kind switch
    {
        StorylineElementKind.Module or StorylineElementKind.Feature => WorkspaceReferenceDomain.Container,
        StorylineElementKind.Slice => WorkspaceReferenceDomain.Slice,
        StorylineElementKind.Command => WorkspaceReferenceDomain.Command,
        StorylineElementKind.Event => WorkspaceReferenceDomain.Event,
        StorylineElementKind.ReadModel => WorkspaceReferenceDomain.View,
        StorylineElementKind.Query => WorkspaceReferenceDomain.Query,
        StorylineElementKind.Screen => WorkspaceReferenceDomain.Screen,
        _ => WorkspaceReferenceDomain.Reaction
    };

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)>? AuthorizationMembers(SyntaxNode node) => node switch
    {
        SpecificationOperationSyntax or SpecificationOperationFailureSyntax or SpecificationCompensatedSyntax => [("operation", WorkspaceReferenceDomain.Operation)],
        PolicyReferenceSyntax => [("name", WorkspaceReferenceDomain.Policy)],
        PersonaSyntax => [("policies", WorkspaceReferenceDomain.Policy), ("audiences", WorkspaceReferenceDomain.Audience)],
        AudienceAvailabilityRequirementSyntax => [("audience", WorkspaceReferenceDomain.Audience)],
        RehearsalGrantSyntax => [("audience", WorkspaceReferenceDomain.Audience)],
        AvailabilityReferenceSyntax => [("availability", WorkspaceReferenceDomain.Availability)],
        UserSyntax => [("personas", WorkspaceReferenceDomain.Persona)],
        StorylineStepSyntax step => [("target", StorylineDomain(step.ElementKind))],
        SpecificationCallerPersonaSyntax => [("name", WorkspaceReferenceDomain.Persona)],
        _ => null
    };
}
