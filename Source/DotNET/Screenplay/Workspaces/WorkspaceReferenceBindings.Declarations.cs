// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceReferenceBindings
{
    static readonly FrozenDictionary<Type, WorkspaceReferenceDomain> _declarationDomains = new Dictionary<Type, WorkspaceReferenceDomain>
    {
        [typeof(ModuleSyntax)] = WorkspaceReferenceDomain.Container,
        [typeof(FeatureSyntax)] = WorkspaceReferenceDomain.Container,
        [typeof(SliceSyntax)] = WorkspaceReferenceDomain.Slice,
        [typeof(ScreenSyntax)] = WorkspaceReferenceDomain.Screen,
        [typeof(DialogTemplateSyntax)] = WorkspaceReferenceDomain.DialogTemplate,
        [typeof(PolicySyntax)] = WorkspaceReferenceDomain.Policy,
        [typeof(PersonaSyntax)] = WorkspaceReferenceDomain.Persona,
        [typeof(AudienceSyntax)] = WorkspaceReferenceDomain.Audience,
        [typeof(AvailabilitySyntax)] = WorkspaceReferenceDomain.Availability,
        [typeof(ConceptSyntax)] = WorkspaceReferenceDomain.Type,
        [typeof(TypeSyntax)] = WorkspaceReferenceDomain.Type,
        [typeof(EventSyntax)] = WorkspaceReferenceDomain.Event,
        [typeof(OperationSyntax)] = WorkspaceReferenceDomain.Operation,
        [typeof(CommandSyntax)] = WorkspaceReferenceDomain.Command,
        [typeof(ReadModelSyntax)] = WorkspaceReferenceDomain.View,
        [typeof(QuerySyntax)] = WorkspaceReferenceDomain.Query,
        [typeof(SpecificationParameterSyntax)] = WorkspaceReferenceDomain.SpecificationParameter,
        [typeof(SystemSyntax)] = WorkspaceReferenceDomain.System,
        [typeof(EventSourceSyntax)] = WorkspaceReferenceDomain.EventSource,
        [typeof(EventStreamSyntax)] = WorkspaceReferenceDomain.EventStream,
        [typeof(EventStreamIdPartSyntax)] = WorkspaceReferenceDomain.EventStreamIdPart,
        [typeof(SinkSyntax)] = WorkspaceReferenceDomain.Sink,
        [typeof(SecretSyntax)] = WorkspaceReferenceDomain.Secret,
        [typeof(RehearsalSyntax)] = WorkspaceReferenceDomain.Rehearsal,
        [typeof(TriggerSyntax)] = WorkspaceReferenceDomain.Trigger,
        [typeof(StateMachineSyntax)] = WorkspaceReferenceDomain.StateMachine,
        [typeof(WorkflowSyntax)] = WorkspaceReferenceDomain.Workflow,
        [typeof(ReactionSyntax)] = WorkspaceReferenceDomain.Reaction,
    }.ToFrozenDictionary();

    static IEnumerable<WorkspaceReferenceDeclaration> Declarations(WorkspaceSyntaxIndex index)
    {
        foreach (var primitive in PrimitiveNames.Claims(index.Entries.Select(entry => entry.Node)) ? PrimitiveNames.Reserved : ConceptSyntax.PrimitiveTypes)
        {
            yield return new($"primitive:{primitive}", primitive, new([]), WorkspaceReferenceDomain.Type, null);
            yield return new($"primitive:{primitive}", primitive, new([]), WorkspaceReferenceDomain.Fixture, null);
        }

        foreach (var entry in index.Entries)
        {
            if (IsHistoricalEvent(entry, index))
            {
                continue;
            }

            foreach (var declaration in DeclarationsAt(entry, index))
            {
                yield return declaration;
            }
        }

        foreach (var view in ImplicitViews(index))
        {
            yield return view;
        }
    }

    // One logical event contract has several source generations but only one current reference target.
    static bool IsHistoricalEvent(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) =>
        entry.Node is EventSyntax historical && index.Entries.Any(other =>
            other.Node is EventSyntax candidate && other.Address?.Equals(entry.Address) == true &&
            candidate.Generation > historical.Generation);

    static IEnumerable<WorkspaceReferenceDeclaration> DeclarationsAt(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        if (AdmitsFixture(entry.Node))
        {
            yield return new(Key(entry), Name(entry.Node)!, Scope(entry, index), WorkspaceReferenceDomain.Fixture, entry);
        }

        if (AbilityDeclaration(entry, index) is { } ability)
        {
            yield return ability;
        }

        if (DomainOf(entry, index) is { } domain)
        {
            var owner = OwnerOf(domain, entry, index);
            var scope = domain == WorkspaceReferenceDomain.EventStream && owner is not null ? new DeclarationScope([owner]) : Scope(entry, index);
            yield return new(Key(entry), Name(entry.Node)!, scope, domain, entry, owner);
        }
    }

    static bool AdmitsFixture(SyntaxNode node) =>
        node is SpecificationExampleSyntax or ConceptSyntax or TypeSyntax or EventSyntax or CommandSyntax or ReadModelSyntax;

    static WorkspaceReferenceDomain? DomainOf(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) =>
        DomainOfType(entry.Node.GetType()) ?? ScopedDomain(entry, index);

    static WorkspaceReferenceDomain? DomainOfType(Type type)
    {
        // Match subclasses of syntax records just as a syntax type pattern would.
        for (var candidate = type; candidate is not null; candidate = candidate.BaseType)
        {
            if (_declarationDomains.TryGetValue(candidate, out var domain))
            {
                return domain;
            }
        }

        return null;
    }

    static WorkspaceReferenceDomain? ScopedDomain(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) => entry.Node switch
    {
        QueryParameterSyntax { Matching: not null } when entry.Member == "filters" => WorkspaceReferenceDomain.QueryFilter,
        ConstraintSyntax when ParentOf(entry, index)?.Node is SliceSyntax => WorkspaceReferenceDomain.Constraint,
        PropertySyntax when IsPropertyOwner(ParentOf(entry, index)?.Node) => WorkspaceReferenceDomain.Property,
        _ => null
    };

    static string? OwnerOf(WorkspaceReferenceDomain domain, WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) => domain switch
    {
        WorkspaceReferenceDomain.Property => PropertyOwner(index.Find(entry.Parent!)!),
        WorkspaceReferenceDomain.QueryFilter => Key(index.Find(entry.Parent!)!),
        WorkspaceReferenceDomain.SpecificationParameter => WorkspaceReferenceMembers.TableOwner(entry, index),
        WorkspaceReferenceDomain.EventStreamIdPart when entry.Parent is { } streamParent => Key(index.Find(streamParent)!),
        WorkspaceReferenceDomain.EventStream when ParentOf(entry, index)?.Node is EventSourceSyntax source => source.Name,
        _ => null
    };

    static WorkspaceSyntaxEntry? ParentOf(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) =>
        entry.Parent is { } parent ? index.Find(parent) : null;

    static bool IsPropertyOwner(SyntaxNode? node) => node is TypeSyntax or CommandSyntax or EventSyntax or ReadModelSyntax;

    static string PropertyOwner(WorkspaceSyntaxEntry owner) => owner.Node is TypeSyntax type ? type.Name : Key(owner);

    static WorkspaceReferenceDeclaration? AbilityDeclaration(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) =>
        entry.Node is AbilitySyntax ability && ParentOf(entry, index)?.Node is SystemSyntax system
            ? new(Key(entry), ability.Name, new([system.Name]), WorkspaceReferenceDomain.Ability, entry)
            : null;

    static IEnumerable<WorkspaceReferenceDeclaration> ImplicitViews(WorkspaceSyntaxIndex index)
    {
        var declaredViews = index.Entries.Where(entry => entry.Node is ReadModelSyntax)
            .Select(entry => Name(entry.Node)).ToHashSet(StringComparer.Ordinal);
        foreach (var entry in index.Entries)
        {
            foreach (var name in ImplicitViewNames(entry.Node))
            {
                var scope = Scope(entry, index);
                if (!declaredViews.Contains(name))
                {
                    yield return new(Key(entry), name, scope, WorkspaceReferenceDomain.View, entry);
                }
            }
        }
    }

    static string[] ImplicitViewNames(SyntaxNode node) => node switch
    {
        ProjectionSyntax projection when !projection.Blocks.OfType<ProjectionVariantSyntax>().Any() => [projection.ReadModel ?? projection.Name],
        ProjectionVariantSyntax variant => [variant.Name],
        ReducerSyntax reducer => [reducer.ReadModel],
        _ => []
    };
}
