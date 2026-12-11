// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Dependencies;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Workspaces;

sealed record WorkspaceReferenceDeclaration(string Key, string Name, DeclarationScope Scope, WorkspaceReferenceDomain Domain, WorkspaceSyntaxEntry? Entry, string? Owner = null);
sealed record WorkspaceReferenceBinding(WorkspaceReferenceMember Reference, WorkspaceReferenceDeclaration? Target, string Outcome);

sealed class WorkspaceReferenceBindings
{
    readonly WorkspaceSyntaxIndex _index;
    readonly WorkspaceReferenceDeclaration[] _declarations;
    readonly Dictionary<(WorkspaceReferenceDomain Domain, string Name), WorkspaceReferenceDeclaration[]> _byName;
    readonly Dictionary<string, string[]> _imports;
    readonly Dictionary<(string? Source, string Stream), WorkspaceReferenceDeclaration[]> _streams;

    internal WorkspaceReferenceBindings(WorkspaceSyntaxIndex index, bool includeInteractions = false, bool includeStreamIdParts = false)
    {
        _index = index;

        // Part keys are positional. Rename preserves node paths; general edits may insert or move streams.
        _declarations = [.. Declarations(index).Where(declaration => includeStreamIdParts || declaration.Domain != WorkspaceReferenceDomain.EventStreamIdPart)];
        _byName = _declarations.GroupBy(declaration => (declaration.Domain, declaration.Name)).ToDictionary(group => group.Key, group => group.ToArray());
        _streams = _declarations.Where(declaration => declaration.Domain == WorkspaceReferenceDomain.EventStream && declaration.Owner is not null)
            .GroupBy(declaration => (declaration.Owner, declaration.Name)).ToDictionary(group => group.Key, group => group.ToArray());
        _imports = index.Entries.Select(entry => entry.Node).OfType<ImportSyntax>().GroupBy(import => import.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(import => import.QualifiedName).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        Bindings = [.. WorkspaceReferenceMembers.All(index).Concat(includeInteractions ? WorkspaceReferenceMembers.Interactions(index) : [])
            .Where(reference => includeStreamIdParts || reference.Domain != WorkspaceReferenceDomain.EventStreamIdPart).Distinct().Select(Bind)];
    }

    internal WorkspaceReferenceBinding[] Bindings { get; }

    internal static DeclarationScope Scope(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        var names = new List<string>();
        var current = entry.Parent is { } parent ? index.Find(parent) : null;
        while (current is not null)
        {
            if (current.Node is ModuleSyntax or FeatureSyntax or SliceSyntax)
            {
                names.Add(Name(current.Node)!);
            }

            current = current.Parent is { } ancestor ? index.Find(ancestor) : null;
        }

        names.Reverse();
        return new(names);
    }

    internal static WorkspaceSyntaxEntry? ResolveQuery(string reference, WorkspaceSyntaxEntry use, WorkspaceSyntaxIndex index)
    {
        var queries = index.Entries.Where(entry => entry.Node is QuerySyntax)
            .Select(entry => (Entry: entry, Declaration: new Declaration(((QuerySyntax)entry.Node).Name, Scope(entry, index)))).ToArray();
        var resolved = ReferenceResolver.Resolve(reference, Scope(use, index), [.. queries.Select(query => query.Declaration)]).Resolved;
        return resolved is null ? null : queries.Single(query => ReferenceEquals(query.Declaration, resolved)).Entry;
    }

    internal static string? Name(SyntaxNode node) => node is QueryToneSyntax tone ? tone.Field : node.GetType().GetProperty("Name")?.GetValue(node) as string;

    internal static string Key(WorkspaceSyntaxEntry entry) => $"{entry.Handle.Document}:{entry.Handle.Path}";

    internal void RequireNoCollisions(Func<WorkspaceSyntaxEntry, bool>? isTarget = null, string? newName = null)
    {
        var blocker = Bindings.FirstOrDefault(binding => binding.Outcome == "compiler-resolution-disagreement" &&
            (isTarget is null || CouldTouch(binding.Reference, isTarget, newName)));
        if (blocker is not null)
        {
            var reference = blocker.Reference;
            var location = reference.Entry.Location;
            var path = _index.Workspace.Documents.Single(document => document.Id == reference.Entry.Handle.Document).Path.Value;
            throw new InvalidWorkspaceAuthoring($"Cannot prove a rename: {reference.Entry.Kind} reference '{reference.Text}' at '{path}({location.Line},{location.Column})' resolves differently in syntax validation and executable binding.");
        }

        foreach (var (key, declarations) in _byName)
        {
            // ESM uses global short-name dictionaries for these domains. Accepting a local winner here
            // would claim safety the executable binder cannot provide.
            if (key.Domain is WorkspaceReferenceDomain.Type or WorkspaceReferenceDomain.Event or WorkspaceReferenceDomain.Command or WorkspaceReferenceDomain.View or WorkspaceReferenceDomain.Query &&
                declarations.Select(declaration => declaration.Key).Distinct(StringComparer.Ordinal).Count() > 1)
            {
                throw new InvalidWorkspaceAuthoring($"Cannot prove a safe rename: colliding {key.Domain} name '{key.Name}' across compiler resolution domains.");
            }
        }
    }

    static IEnumerable<WorkspaceReferenceDeclaration> Declarations(WorkspaceSyntaxIndex index)
    {
        foreach (var primitive in ConceptSyntax.PrimitiveTypes)
        {
            yield return new($"primitive:{primitive}", primitive, new([]), WorkspaceReferenceDomain.Type, null);
            yield return new($"primitive:{primitive}", primitive, new([]), WorkspaceReferenceDomain.Fixture, null);
        }

        foreach (var entry in index.Entries)
        {
            // One logical event contract has several source generations but only one current reference target.
            if (entry.Node is EventSyntax historical && index.Entries.Any(other =>
                other.Node is EventSyntax candidate && other.Address?.Equals(entry.Address) == true &&
                candidate.Generation > historical.Generation))
            {
                continue;
            }

            if (entry.Node is SpecificationExampleSyntax or ConceptSyntax or TypeSyntax or EventSyntax or CommandSyntax or ReadModelSyntax)
            {
                yield return new(Key(entry), Name(entry.Node)!, Scope(entry, index), WorkspaceReferenceDomain.Fixture, entry);
            }

            if (AbilityDeclaration(entry, index) is { } ability) yield return ability;

            WorkspaceReferenceDomain? domain = entry.Node switch
            {
                ModuleSyntax or FeatureSyntax => WorkspaceReferenceDomain.Container,
                SliceSyntax => WorkspaceReferenceDomain.Slice,
                ConceptSyntax or TypeSyntax => WorkspaceReferenceDomain.Type,
                EventSyntax => WorkspaceReferenceDomain.Event,
                OperationSyntax => WorkspaceReferenceDomain.Operation,
                SystemSyntax => WorkspaceReferenceDomain.System,
                EventSourceSyntax => WorkspaceReferenceDomain.EventSource,
                EventStreamSyntax => WorkspaceReferenceDomain.EventStream,
                EventStreamIdPartSyntax => WorkspaceReferenceDomain.EventStreamIdPart,
                CommandSyntax => WorkspaceReferenceDomain.Command,
                ReadModelSyntax => WorkspaceReferenceDomain.View,
                QuerySyntax => WorkspaceReferenceDomain.Query,
                QueryParameterSyntax { Matching: not null } when entry.Member == "filters" => WorkspaceReferenceDomain.QueryFilter,
                ScreenSyntax => WorkspaceReferenceDomain.Screen,
                DialogTemplateSyntax => WorkspaceReferenceDomain.DialogTemplate,
                PolicySyntax => WorkspaceReferenceDomain.Policy,
                PersonaSyntax => WorkspaceReferenceDomain.Persona,
                AudienceSyntax => WorkspaceReferenceDomain.Audience,
                AvailabilitySyntax => WorkspaceReferenceDomain.Availability,
                SinkSyntax => WorkspaceReferenceDomain.Sink,
                SecretSyntax => WorkspaceReferenceDomain.Secret,
                RehearsalSyntax => WorkspaceReferenceDomain.Rehearsal,
                SpecificationParameterSyntax => WorkspaceReferenceDomain.SpecificationParameter,
                TriggerSyntax => WorkspaceReferenceDomain.Trigger,
                StateMachineSyntax => WorkspaceReferenceDomain.StateMachine,
                WorkflowSyntax => WorkspaceReferenceDomain.Workflow,
                ReactionSyntax => WorkspaceReferenceDomain.Reaction,
                ConstraintSyntax when entry.Parent is { } constraintParent && index.Find(constraintParent)?.Node is SliceSyntax => WorkspaceReferenceDomain.Constraint,
                PropertySyntax when entry.Parent is { } parent && index.Find(parent)?.Node is TypeSyntax or CommandSyntax or EventSyntax or ReadModelSyntax => WorkspaceReferenceDomain.Property,
                _ => null
            };
            if (domain is { } actual)
            {
                var owner = actual switch
                {
                    WorkspaceReferenceDomain.Property => index.Find(entry.Parent!)!.Node is TypeSyntax type ? type.Name : Key(index.Find(entry.Parent!)!),
                    WorkspaceReferenceDomain.QueryFilter => Key(index.Find(entry.Parent!)!),
                    WorkspaceReferenceDomain.SpecificationParameter => WorkspaceReferenceMembers.TableOwner(entry, index),
                    WorkspaceReferenceDomain.EventStreamIdPart when entry.Parent is { } streamParent => Key(index.Find(streamParent)!),
                    WorkspaceReferenceDomain.EventStream when entry.Parent is { } parent && index.Find(parent)?.Node is EventSourceSyntax source => source.Name,
                    _ => null
                };
                var scope = actual == WorkspaceReferenceDomain.EventStream && owner is not null ? new DeclarationScope([owner]) : Scope(entry, index);
                yield return new(Key(entry), Name(entry.Node)!, scope, actual, entry, owner);
            }
        }

        var declaredViews = index.Entries.Where(entry => entry.Node is ReadModelSyntax)
            .Select(entry => Name(entry.Node)!).ToHashSet(StringComparer.Ordinal);
        foreach (var entry in index.Entries)
        {
            string[] names = entry.Node switch
            {
                ProjectionSyntax projection when !projection.Blocks.OfType<ProjectionVariantSyntax>().Any() => [projection.ReadModel ?? projection.Name],
                ProjectionVariantSyntax variant => [variant.Name],
                ReducerSyntax reducer => [reducer.ReadModel],
                _ => []
            };
            foreach (var name in names)
            {
                var scope = Scope(entry, index);
                if (!declaredViews.Contains(name))
                {
                    yield return new(Key(entry), name, scope, WorkspaceReferenceDomain.View, entry);
                }
            }
        }
    }

    static WorkspaceReferenceDeclaration? AbilityDeclaration(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) =>
        entry.Node is AbilitySyntax ability && entry.Parent is { } parent && index.Find(parent)?.Node is SystemSyntax system
            ? new(Key(entry), ability.Name, new([system.Name]), WorkspaceReferenceDomain.Ability, entry)
            : null;

    static bool AdmitsImports(WorkspaceReferenceMember reference) => reference.Domain switch
    {
        WorkspaceReferenceDomain.Type or WorkspaceReferenceDomain.Event or WorkspaceReferenceDomain.View or WorkspaceReferenceDomain.Fixture or WorkspaceReferenceDomain.Reaction or WorkspaceReferenceDomain.Constraint => true,
        WorkspaceReferenceDomain.Trigger => reference.Entry.Node is NamedTriggerSourceSyntax,
        WorkspaceReferenceDomain.Command => reference.Entry.Node is InvokesSyntax or SpecificationInvocationSyntax,
        _ => false
    };

    bool CouldTouch(WorkspaceReferenceMember reference, Func<WorkspaceSyntaxEntry, bool> isTarget, string? newName)
    {
        if (CouldReclassifyCommandStream(reference, isTarget, newName)) return true;

        var dot = reference.Text.LastIndexOf('.');
        var name = reference.Text[(dot + 1)..];
        var declarations = _byName.GetValueOrDefault((reference.Domain, name)) ?? [];
        if (reference.Entry.Node is NamedTriggerSourceSyntax)
        {
            declarations = [.. declarations, .. _byName.GetValueOrDefault((WorkspaceReferenceDomain.Event, name)) ?? []];
        }

        // Either resolver can consider the short name. A qualified use can also name a parent being renamed.
        return declarations.Any(declaration => declaration.Entry is { } entry &&
            (isTarget(entry) || (dot >= 0 && WorkspaceReferenceMembers.Parents(entry, _index).Any(isTarget))));
    }

    bool CouldReclassifyCommandStream(WorkspaceReferenceMember reference, Func<WorkspaceSyntaxEntry, bool> isTarget, string? newName)
    {
        // With no matching source, `stream Source.Name` can parse as a command property of type Source.Name.
        if (reference.Domain != WorkspaceReferenceDomain.Type || newName is null) return false;
        var parts = reference.Text.Split('.');
        if (parts.Length != 2 || parts[0] != newName || !IsCommandStreamProperty(reference.Entry)) return false;
        return _declarations.Any(declaration => declaration.Domain == WorkspaceReferenceDomain.EventSource && isTarget(declaration.Entry!));
    }

    bool IsCommandStreamProperty(WorkspaceSyntaxEntry entry) =>
        entry.Parent is { } parent && _index.Find(parent)?.Node is PropertySyntax property && string.Equals(property.Name, "stream", StringComparison.Ordinal) &&
        WorkspaceReferenceMembers.Parents(entry, _index).Any(ancestor => ancestor.Node is CommandSyntax);

    WorkspaceReferenceBinding BindAbility(WorkspaceReferenceMember reference)
    {
        var dot = reference.Text.IndexOf('.');
        var system = reference.Text[..dot];
        var abilities = (_byName.GetValueOrDefault((WorkspaceReferenceDomain.Ability, reference.Text[(dot + 1)..])) ?? [])
            .Where(declaration => declaration.Scope.Segments[0] == system).Take(2).ToArray();
        return abilities.Length switch
        {
            0 => new(reference, null, "unresolved"),
            1 => new(reference, abilities[0], "resolved"),
            _ => new(reference, null, "ambiguous")
        };
    }

    WorkspaceReferenceBinding Bind(WorkspaceReferenceMember reference)
    {
        var domain = reference.Domain;

        if (domain == WorkspaceReferenceDomain.Ability) return BindAbility(reference);

        // A storyline step resolves like the compiler resolves it (StorylineDeclarations), not as a sibling dependency.
        if (domain == WorkspaceReferenceDomain.Container && reference.Entry.Node is not StorylineStepSyntax)
        {
            var containers = _declarations.Where(declaration => declaration.Domain == domain)
                .DistinctBy(declaration => (declaration.Name, Scope: string.Join('.', declaration.Scope.Segments))).ToArray();
            var dependencyResolution = DeclaredDependencyTargets.Resolve(
                reference.Text,
                Scope(reference.Entry, _index),
                [.. containers.Select(declaration => new Declaration(declaration.Name, declaration.Scope))]);
            var target = dependencyResolution.Resolved is { } container
                ? containers.Single(declaration => declaration.Name == container.Name && declaration.Scope.Segments.SequenceEqual(container.Scope.Segments)) : null;
            var outcome = dependencyResolution.IsUnresolved ? "unresolved" : "ambiguous";
            return new(reference, target, target is not null ? "resolved" : outcome);
        }

        if (domain is WorkspaceReferenceDomain.EventSource or WorkspaceReferenceDomain.EventStream)
        {
            var parents = _byName.GetValueOrDefault((WorkspaceReferenceDomain.EventSource, domain == WorkspaceReferenceDomain.EventSource ? reference.Text : reference.Owner ?? string.Empty)) ?? [];
            if (parents.Length != 1) return new(reference, null, parents.Length == 0 ? "unresolved" : "ambiguous");
            var targets = domain == WorkspaceReferenceDomain.EventSource ? parents : _streams.GetValueOrDefault((reference.Owner, reference.Text)) ?? [];
            var outcome = targets.Length switch { 0 => "unresolved", 1 => "resolved", _ => "ambiguous" };
            return new(reference, targets.Length == 1 ? targets[0] : null, outcome);
        }
        if (domain == WorkspaceReferenceDomain.Operation && _index.OwningSlice(reference.Entry) is { } slice)
        {
            var operationResolution = _index.Productions.Resolve(reference.Text, slice);
            var operationMatches = operationResolution.Kind == AuthoringProductionKind.Operation
                ? _declarations.Where(declaration => ReferenceEquals(declaration.Entry?.Node, operationResolution.Declaration?.Node)).Take(2).ToArray() : [];
            var target = operationMatches.Length == 1 ? operationMatches[0] : null;
            var outcome = operationMatches.Length > 1 || operationResolution.Kind == AuthoringProductionKind.Ambiguous ? "ambiguous" : "unresolved";
            return new(reference, target, target is not null ? "resolved" : outcome);
        }

        if (domain is WorkspaceReferenceDomain.Property or WorkspaceReferenceDomain.SpecificationParameter or WorkspaceReferenceDomain.EventStreamIdPart or WorkspaceReferenceDomain.QueryFilter)
        {
            var properties = (_byName.GetValueOrDefault((domain, reference.Text)) ?? [])
                .Where(declaration => declaration.Owner == reference.Owner).ToArray();
            return properties.Length == 1
                ? new(reference, properties[0], "resolved")
                : new(reference, null, properties.Length == 0 ? "unresolved" : "ambiguous");
        }

        if (reference.Text.Contains('.') && (domain is WorkspaceReferenceDomain.Type or WorkspaceReferenceDomain.Policy or WorkspaceReferenceDomain.Trigger ||
            (domain == WorkspaceReferenceDomain.Event && reference.Entry.Node is not (SpecificationEventSyntax or SpecificationRedeliverySyntax) &&
                !(reference.Entry.Node is ProducesSyntax && reference.Entry.Parent is { } productionParent && _index.Find(productionParent)?.Node is InvocationRefusalSyntax)) ||
            reference.Entry.Node is ReadsSyntax or ProjectionSyntax or ReducerSyntax))
        {
            return new(reference, null, "compiler-resolution-disagreement");
        }

        var name = reference.Text.Split('.')[^1];
        var declarations = _byName.GetValueOrDefault((domain, name)) ?? [];
        var scope = Scope(reference.Entry, _index);
        var imports = AdmitsImports(reference) ? _imports.GetValueOrDefault(reference.Text) ?? [] : [];

        // A reaction names an event (including an import) before a declared trigger.
        if (domain == WorkspaceReferenceDomain.Trigger && reference.Entry.Node is NamedTriggerSourceSyntax)
        {
            var events = _byName.GetValueOrDefault((WorkspaceReferenceDomain.Event, name)) ?? [];
            if (events.Length > 0 || imports.Length > 0) declarations = events;
        }
        if (imports.Length > 0 && !declarations.Any(declaration => declaration.Name == reference.Text &&
            (domain == WorkspaceReferenceDomain.Type || declaration.Scope.SharesPrefixWith(scope, scope.Depth))))
        {
            return imports.Length == 1
                ? new(reference, new($"import:{imports[0]}", reference.Text, new([]), domain, null), "resolved")
                : new(reference, null, "ambiguous-import");
        }

        var resolution = ReferenceResolver.Resolve(reference.Text, scope, [.. declarations.Select(declaration => new Declaration(declaration.Name, declaration.Scope))]);
        if (resolution.Resolved is not { } resolved)
        {
            var disagreement = resolution.IsUnresolved && declarations.Length > 0 && reference.Text.Contains('.') &&
                domain is WorkspaceReferenceDomain.Event or WorkspaceReferenceDomain.Command or WorkspaceReferenceDomain.View or WorkspaceReferenceDomain.Query;
            var outcome = resolution.IsUnresolved ? "unresolved" : "ambiguous";
            return new(reference, null, disagreement ? "compiler-resolution-disagreement" : outcome);
        }

        var matches = declarations.Where(declaration => declaration.Name == resolved.Name && declaration.Scope.Segments.SequenceEqual(resolved.Scope.Segments)).ToArray();
        if (matches.Length != 1)
        {
            return new(reference, null, "ambiguous");
        }

        if (domain is WorkspaceReferenceDomain.Type or WorkspaceReferenceDomain.Event or WorkspaceReferenceDomain.Command or WorkspaceReferenceDomain.View or WorkspaceReferenceDomain.Query &&
            declarations.Count(declaration => declaration.Name == resolved.Name) != 1)
        {
            return new(reference, null, "compiler-resolution-disagreement");
        }

        return new(reference, matches[0], "resolved");
    }
}
