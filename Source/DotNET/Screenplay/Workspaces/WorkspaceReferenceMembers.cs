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
    internal static IEnumerable<WorkspaceReferenceMember> All(WorkspaceSyntaxIndex index)
    {
        foreach (var entry in index.Entries)
        {
            foreach (var (member, domain) in Members(entry, index))
            {
                var property = entry.Node.GetType().GetProperty(char.ToUpperInvariant(member[0]) + member[1..])!;
                var value = property.GetValue(entry.Node);
                if (value is string text && text.Length > 0)
                {
                    if (IsBehaviorParameter(entry, index, text)) continue;
                    var owner = domain switch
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
                    if ((domain != WorkspaceReferenceDomain.Property && entry.Node is not ScreenDataFilterSyntax) || owner is not null)
                    {
                        yield return new(entry, member, null, text, domain, owner);
                    }
                }
                else if (value is IEnumerable values and not string)
                {
                    var position = 0;
                    foreach (var item in values)
                    {
                        if (item is string name)
                        {
                            yield return new(entry, member, position, name, domain);
                        }

                        position++;
                    }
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

    // Move-only operands: parameters are bound at their uses site, never as declaration names.
    internal static IEnumerable<WorkspaceReferenceMember> Interactions(WorkspaceSyntaxIndex index)
    {
        var parameters = new Dictionary<(string Behavior, string Parameter), HashSet<WorkspaceReferenceDomain>>();
        foreach (var entry in index.Entries)
        {
            var operand = entry.Node switch
            {
                ExecuteCommandActionSyntax execute => new WorkspaceReferenceMember(entry, "command", null, execute.Command, WorkspaceReferenceDomain.Command),
                NavigateActionSyntax navigate => new WorkspaceReferenceMember(entry, "screen", null, navigate.Screen, WorkspaceReferenceDomain.Screen),
                RefreshQueryActionSyntax refresh => new WorkspaceReferenceMember(entry, "query", null, refresh.Query, WorkspaceReferenceDomain.Query),
                _ => null
            };
            if (operand is null) continue;
            var behavior = Parents(entry, index).Select(parent => parent.Node).OfType<BehaviorSyntax>().FirstOrDefault();
            if (behavior?.Name is { } name && behavior.Parameters.Any(parameter => parameter.Name == operand.Text))
            {
                var key = (name, operand.Text);
                if (!parameters.TryGetValue(key, out var domains)) parameters[key] = domains = [];
                domains.Add(operand.Domain);
                continue;
            }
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

    internal static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)> Members(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        var parent = entry.Parent is { } handle ? index.Find(handle) : null;
        if (entry.Node is ProducesSyntax production && parent?.Node is not InvocationRefusalSyntax && index.OwningSlice(entry) is { } slice && !index.Productions.IsEventProduction(production, slice))
            return [("event", WorkspaceReferenceDomain.Operation)];

        // 'from <Event>' inside 'source events' consumes an event; the same setting name under other sources is opaque.
        if (entry.Node is CaptureSourceSettingSyntax setting && setting.Name == CaptureEventsSource.FromSetting && parent?.Node is CaptureSourceSyntax source && CaptureEventsSource.IsEvents(source))
            return [("value", WorkspaceReferenceDomain.Event)];

        if (entry.Node is WorkflowNodeSyntax { By: { } by })
        {
            var domain = index.Entries.Any(candidate => candidate.Node is PersonaSyntax persona && persona.Name == by) ? WorkspaceReferenceDomain.Persona : WorkspaceReferenceDomain.Policy;
            return EventMembers(entry.Node).Concat(OtherMembers(entry, index)).Append(("by", domain));
        }

        return EventMembers(entry.Node).Concat(OtherMembers(entry, index));
    }

    // The event-name catalog shared by repair consumer detection, rename and reference validation.
    // The syntax index recursively visits additional constraint rules, projection children/nested/variants,
    // reaction productions, capture appends, specification occurrences and screen/behavior interactions.
    // Policies have no typed event member; their code/files (like imports) go through WorkspaceOpaqueText.
    static string? QueryFilterOwner(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        if (entry.Node is PathExpressionSyntax && Parents(entry, index).FirstOrDefault(ancestor => ancestor.Node is QuerySyntax) is { } query)
            return WorkspaceReferenceBindings.Key(query);

        if (entry.Node is ScreenTableSearchSyntax search)
            return WorkspaceReferenceBindings.ResolveQuery(search.Query, entry, index) is { } target ? WorkspaceReferenceBindings.Key(target) : null;

        if (entry.Node is ScreenDataFilterSyntax filter && entry.Parent is { } parent && index.Find(parent) is { Node: ScreenDataSyntax data } source)
        {
            var queryOwner = WorkspaceReferenceBindings.ResolveQuery(data.Query, source, index);
            return queryOwner?.Node is QuerySyntax syntax && syntax.Filters.Any(parameter => parameter.Name == filter.Argument && parameter.Matching is not null)
                ? WorkspaceReferenceBindings.Key(queryOwner) : null;
        }

        return MatchingArgumentQuery(entry, index) is { } owner ? WorkspaceReferenceBindings.Key(owner) : null;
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

    static IEnumerable<(string Member, WorkspaceReferenceDomain Domain)> EventMembers(SyntaxNode node) => node switch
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
