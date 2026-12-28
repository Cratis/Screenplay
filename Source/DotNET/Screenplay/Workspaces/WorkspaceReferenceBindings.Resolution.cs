// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Dependencies;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceReferenceBindings
{
    static bool AdmitsImports(WorkspaceReferenceMember reference) => reference.Domain switch
    {
        WorkspaceReferenceDomain.Type or WorkspaceReferenceDomain.Event or WorkspaceReferenceDomain.View or WorkspaceReferenceDomain.Fixture or WorkspaceReferenceDomain.Reaction or WorkspaceReferenceDomain.Constraint => true,
        WorkspaceReferenceDomain.Trigger => reference.Entry.Node is NamedTriggerSourceSyntax,
        WorkspaceReferenceDomain.Command => reference.Entry.Node is InvokesSyntax or SpecificationInvocationSyntax,
        _ => false
    };

    static bool RequiresUniqueShortName(WorkspaceReferenceDomain domain) =>
        domain is WorkspaceReferenceDomain.Type or WorkspaceReferenceDomain.Event or WorkspaceReferenceDomain.Command or WorkspaceReferenceDomain.View or WorkspaceReferenceDomain.Query;

    static WorkspaceReferenceBinding BindUnique(WorkspaceReferenceMember reference, WorkspaceReferenceDeclaration[] matches) => matches.Length switch
    {
        0 => new(reference, null, "unresolved"),
        1 => new(reference, matches[0], "resolved"),
        _ => new(reference, null, "ambiguous", matches)
    };

    static bool DeclaresNameInScope(WorkspaceReferenceDeclaration declaration, WorkspaceReferenceMember reference, DeclarationScope scope) =>
        declaration.Name == reference.Text && (reference.Domain == WorkspaceReferenceDomain.Type || declaration.Scope.SharesPrefixWith(scope, scope.Depth));

    static bool MatchesDeclaration(WorkspaceReferenceDeclaration declaration, Declaration resolved) =>
        declaration.Name == resolved.Name && declaration.Scope.Segments.SequenceEqual(resolved.Scope.Segments);

    static string UnresolvedOutcome(WorkspaceReferenceMember reference, bool unresolved, bool hasCandidates)
    {
        if (!unresolved)
        {
            return "ambiguous";
        }

        return hasCandidates && CanDisagreeOnQualifiedName(reference.Domain) && reference.Text.Contains('.')
            ? "compiler-resolution-disagreement"
            : "unresolved";
    }

    static bool CanDisagreeOnQualifiedName(WorkspaceReferenceDomain domain) =>
        domain is WorkspaceReferenceDomain.Event or WorkspaceReferenceDomain.Command or WorkspaceReferenceDomain.View or WorkspaceReferenceDomain.Query;

    static WorkspaceReferenceBinding ResolveDeclaration(
        WorkspaceReferenceMember reference,
        DeclarationScope scope,
        WorkspaceReferenceDeclaration[] declarations)
    {
        var resolution = ReferenceResolver.Resolve(reference.Text, scope, [.. declarations.Select(declaration => new Declaration(declaration.Name, declaration.Scope))]);
        if (resolution.Resolved is not { } resolved)
        {
            var candidates = declarations.Where(declaration => resolution.Ambiguous.Any(match => MatchesDeclaration(declaration, match))).ToArray();
            return new(reference, null, UnresolvedOutcome(reference, resolution.IsUnresolved, declarations.Length > 0), candidates);
        }

        var matches = declarations.Where(declaration => MatchesDeclaration(declaration, resolved)).ToArray();
        if (matches.Length != 1)
        {
            return new(reference, null, "ambiguous", matches);
        }

        return RequiresUniqueShortName(reference.Domain) && declarations.Count(declaration => declaration.Name == resolved.Name) != 1
            ? new(reference, null, "compiler-resolution-disagreement")
            : new(reference, matches[0], "resolved");
    }

    WorkspaceReferenceBinding Bind(WorkspaceReferenceMember reference) => reference.Domain switch
    {
        WorkspaceReferenceDomain.Ability => BindAbility(reference),

        // Storyline steps use compiler resolution (StorylineDeclarations), not sibling dependencies.
        WorkspaceReferenceDomain.Container when reference.Entry.Node is not StorylineStepSyntax => BindDependency(reference),
        WorkspaceReferenceDomain.EventSource or WorkspaceReferenceDomain.EventStream => BindStream(reference),
        WorkspaceReferenceDomain.Operation when _index.OwningSlice(reference.Entry) is { } slice => BindOperation(reference, slice),
        WorkspaceReferenceDomain.Property or WorkspaceReferenceDomain.SpecificationParameter or WorkspaceReferenceDomain.EventStreamIdPart or WorkspaceReferenceDomain.QueryFilter => BindOwnedMember(reference),
        _ => BindDeclaration(reference)
    };

    WorkspaceReferenceBinding BindAbility(WorkspaceReferenceMember reference)
    {
        var dot = reference.Text.IndexOf('.');
        var system = reference.Text[..dot];
        var abilities = (_byName.GetValueOrDefault((WorkspaceReferenceDomain.Ability, reference.Text[(dot + 1)..])) ?? [])
            .Where(declaration => declaration.Scope.Segments[0] == system).Take(2).ToArray();
        return BindUnique(reference, abilities);
    }

    WorkspaceReferenceBinding BindDependency(WorkspaceReferenceMember reference)
    {
        var containers = _declarations.Where(declaration => declaration.Domain == reference.Domain)
            .DistinctBy(declaration => (declaration.Name, Scope: string.Join('.', declaration.Scope.Segments))).ToArray();
        var resolution = DeclaredDependencyTargets.Resolve(
            reference.Text,
            Scope(reference.Entry, _index),
            [.. containers.Select(declaration => new Declaration(declaration.Name, declaration.Scope))]);
        return resolution.Resolved is { } container
            ? new(reference, containers.Single(declaration => MatchesDeclaration(declaration, container)), "resolved")
            : new(reference, null, resolution.IsUnresolved ? "unresolved" : "ambiguous");
    }

    WorkspaceReferenceBinding BindStream(WorkspaceReferenceMember reference)
    {
        var isSource = reference.Domain == WorkspaceReferenceDomain.EventSource;
        var source = isSource ? reference.Text : reference.Owner ?? string.Empty;
        var parents = _byName.GetValueOrDefault((WorkspaceReferenceDomain.EventSource, source)) ?? [];
        return isSource || parents.Length != 1
            ? BindUnique(reference, parents)
            : BindUnique(reference, _streams.GetValueOrDefault((reference.Owner, reference.Text)) ?? []);
    }

    WorkspaceReferenceBinding BindOperation(WorkspaceReferenceMember reference, SliceSyntax slice)
    {
        var resolution = _index.Productions.Resolve(reference.Text, slice);
        if (resolution.Kind == AuthoringProductionKind.Ambiguous)
        {
            return new(reference, null, "ambiguous");
        }

        var matches = resolution.Kind == AuthoringProductionKind.Operation
            ? _declarations.Where(declaration => ReferenceEquals(declaration.Entry?.Node, resolution.Declaration?.Node)).Take(2).ToArray() : [];
        return BindUnique(reference, matches);
    }

    WorkspaceReferenceBinding BindOwnedMember(WorkspaceReferenceMember reference) =>
        BindUnique(reference, [.. (_byName.GetValueOrDefault((reference.Domain, reference.Text)) ?? [])
            .Where(declaration => declaration.Owner == reference.Owner)]);

    WorkspaceReferenceBinding BindDeclaration(WorkspaceReferenceMember reference) => reference.Domain == WorkspaceReferenceDomain.Rehearsal
        ? BindUnique(reference, RehearsalCandidates(reference.Text))
        : BindScopedDeclaration(reference);

    WorkspaceReferenceBinding BindScopedDeclaration(WorkspaceReferenceMember reference)
    {
        if (reference.Text.Contains('.') && DisallowsQualification(reference))
        {
            return new(reference, null, "compiler-resolution-disagreement");
        }

        var name = reference.Text.Split('.')[^1];
        var scope = Scope(reference.Entry, _index);
        var imports = AdmitsImports(reference) ? _imports.GetValueOrDefault(reference.Text) ?? [] : [];
        var declarations = ReferenceCandidates(reference, name, imports);
        if (imports.Length > 0 && !declarations.Any(declaration => DeclaresNameInScope(declaration, reference, scope)))
        {
            return imports.Length == 1
                ? new(reference, new($"import:{imports[0]}", reference.Text, new([]), reference.Domain, null), "resolved")
                : new(reference, null, "ambiguous-import");
        }

        return ResolveDeclaration(reference, scope, declarations);
    }

    bool DisallowsQualification(WorkspaceReferenceMember reference) => reference.Domain switch
    {
        WorkspaceReferenceDomain.Type or WorkspaceReferenceDomain.Policy or WorkspaceReferenceDomain.Trigger => true,
        WorkspaceReferenceDomain.Event when !AdmitsQualifiedEvent(reference.Entry) => true,
        _ => reference.Entry.Node is ReadsSyntax or ProjectionSyntax or ReducerSyntax
    };

    bool AdmitsQualifiedEvent(WorkspaceSyntaxEntry entry) =>
        entry.Node is SpecificationEventSyntax or SpecificationRedeliverySyntax || IsInvocationRefusalProduction(entry);

    bool IsInvocationRefusalProduction(WorkspaceSyntaxEntry entry) =>
        entry.Node is ProducesSyntax && entry.Parent is { } parent && _index.Find(parent)?.Node is InvocationRefusalSyntax;

    WorkspaceReferenceDeclaration[] RehearsalCandidates(string name) =>
        [.. _declarations.Where(declaration => declaration.Domain == WorkspaceReferenceDomain.Rehearsal &&
            string.Equals(declaration.Name, name, StringComparison.OrdinalIgnoreCase))];

    WorkspaceReferenceDeclaration[] ReferenceCandidates(WorkspaceReferenceMember reference, string name, string[] imports)
    {
        var declarations = _byName.GetValueOrDefault((reference.Domain, name)) ?? [];

        // A reaction names an event (including an import) before a declared trigger.
        if (reference is not { Domain: WorkspaceReferenceDomain.Trigger, Entry.Node: NamedTriggerSourceSyntax })
        {
            return declarations;
        }

        var events = _byName.GetValueOrDefault((WorkspaceReferenceDomain.Event, name)) ?? [];
        return events.Length > 0 || imports.Length > 0 ? events : declarations;
    }
}
