// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

sealed record WorkspaceReferenceDeclaration(string Key, string Name, DeclarationScope Scope, WorkspaceReferenceDomain Domain, WorkspaceSyntaxEntry? Entry, string? Owner = null);
sealed record WorkspaceReferenceBinding(WorkspaceReferenceMember Reference, WorkspaceReferenceDeclaration? Target, string Outcome, WorkspaceReferenceDeclaration[]? Candidates = null);

internal sealed partial class WorkspaceReferenceBindings
{
    readonly WorkspaceSyntaxIndex _index;
    readonly WorkspaceReferenceDeclaration[] _declarations;
    readonly Dictionary<(WorkspaceReferenceDomain Domain, string Name), WorkspaceReferenceDeclaration[]> _byName;
    readonly Dictionary<string, string[]> _imports;
    readonly Dictionary<(string? Source, string Stream), WorkspaceReferenceDeclaration[]> _streams;

    internal WorkspaceReferenceBindings(
        WorkspaceSyntaxIndex index,
        bool includeInteractions = false,
        bool includeStreamIdParts = false,
        bool includeScreenRenameReferences = false)
    {
        _index = index;

        // Part keys are positional. Rename preserves node paths; general edits may insert or move streams.
        _declarations = [.. Declarations(index).Where(declaration => IncludesDomain(declaration.Domain, includeStreamIdParts))];
        _byName = _declarations.GroupBy(declaration => (declaration.Domain, declaration.Name)).ToDictionary(group => group.Key, group => group.ToArray());
        _streams = _declarations.Where(IsOwnedStream)
            .GroupBy(declaration => (declaration.Owner, declaration.Name)).ToDictionary(group => group.Key, group => group.ToArray());
        _imports = index.Entries.Select(entry => entry.Node).OfType<ImportSyntax>().GroupBy(import => import.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(import => import.QualifiedName).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        Bindings = [.. WorkspaceReferenceMembers.All(index, includeScreenRenameReferences).Concat(includeInteractions ? WorkspaceReferenceMembers.Interactions(index) : [])
            .Where(reference => IncludesDomain(reference.Domain, includeStreamIdParts)).Distinct().Select(Bind)];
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

    internal static WorkspaceSyntaxEntry? ResolveQuery(string reference, WorkspaceSyntaxEntry use, WorkspaceSyntaxIndex index) =>
        Resolve<QuerySyntax>(reference, use, index, query => query.Name);

    internal static WorkspaceSyntaxEntry? ResolveScreen(string reference, WorkspaceSyntaxEntry use, WorkspaceSyntaxIndex index) =>
        Resolve<ScreenSyntax>(reference, use, index, screen => screen.Name);

    internal static string? Name(SyntaxNode node) => node switch
    {
        QueryToneSyntax tone => tone.Field,
        QueryComputedFieldSyntax computed => computed.Field,
        _ => node.GetType().GetProperty("Name")?.GetValue(node) as string
    };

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

        RequireUniqueShortNames();
    }

    static WorkspaceSyntaxEntry? Resolve<TNode>(string reference, WorkspaceSyntaxEntry use, WorkspaceSyntaxIndex index, Func<TNode, string> name)
        where TNode : SyntaxNode
    {
        var candidates = index.Entries.Where(entry => entry.Node is TNode)
            .Select(entry => (Entry: entry, Declaration: new Declaration(name((TNode)entry.Node), Scope(entry, index)))).ToArray();
        var resolved = ReferenceResolver.Resolve(reference, Scope(use, index), [.. candidates.Select(candidate => candidate.Declaration)]).Resolved;
        return resolved is null ? null : candidates.Single(candidate => ReferenceEquals(candidate.Declaration, resolved)).Entry;
    }

    static bool IncludesDomain(WorkspaceReferenceDomain domain, bool includeStreamIdParts) =>
        includeStreamIdParts || domain != WorkspaceReferenceDomain.EventStreamIdPart;

    static bool IsOwnedStream(WorkspaceReferenceDeclaration declaration) =>
        declaration is { Domain: WorkspaceReferenceDomain.EventStream, Owner: not null };

    void RequireUniqueShortNames()
    {
        // ESM uses global short-name dictionaries for these domains. Accepting a local winner here
        // would claim safety the executable binder cannot provide.
        foreach (var (key, declarations) in _byName.Where(entry => RequiresUniqueShortName(entry.Key.Domain)))
        {
            if (declarations.Select(declaration => declaration.Key).Distinct(StringComparer.Ordinal).Count() > 1)
            {
                throw new InvalidWorkspaceAuthoring($"Cannot prove a safe rename: colliding {key.Domain} name '{key.Name}' across compiler resolution domains.");
            }
        }
    }

    bool CouldTouch(WorkspaceReferenceMember reference, Func<WorkspaceSyntaxEntry, bool> isTarget, string? newName)
    {
        if (CouldReclassifyCommandStream(reference, isTarget, newName))
        {
            return true;
        }

        var dot = reference.Text.LastIndexOf('.');
        var name = reference.Text[(dot + 1)..];
        var declarations = _byName.GetValueOrDefault((reference.Domain, name)) ?? [];
        if (reference.Entry.Node is NamedTriggerSourceSyntax)
        {
            declarations = [.. declarations, .. _byName.GetValueOrDefault((WorkspaceReferenceDomain.Event, name)) ?? []];
        }

        // Either resolver can consider the short name. A qualified use can also name a parent being renamed.
        return declarations.Any(declaration => declaration.Entry is { } entry && TouchesTarget(entry, isTarget, qualified: dot >= 0));
    }

    bool TouchesTarget(WorkspaceSyntaxEntry entry, Func<WorkspaceSyntaxEntry, bool> isTarget, bool qualified) =>
        isTarget(entry) || (qualified && WorkspaceReferenceMembers.Parents(entry, _index).Any(isTarget));

    bool CouldReclassifyCommandStream(WorkspaceReferenceMember reference, Func<WorkspaceSyntaxEntry, bool> isTarget, string? newName)
    {
        // With no matching source, `stream Source.Name` can parse as a command property of type Source.Name.
        if (reference.Domain != WorkspaceReferenceDomain.Type || newName is null)
        {
            return false;
        }

        if (reference.Text.Split('.') is not [var source, _] || source != newName)
        {
            return false;
        }

        if (!IsCommandStreamProperty(reference.Entry))
        {
            return false;
        }

        return _declarations.Any(declaration => declaration.Domain == WorkspaceReferenceDomain.EventSource && isTarget(declaration.Entry!));
    }

    bool IsCommandStreamProperty(WorkspaceSyntaxEntry entry) =>
        entry.Parent is { } parent && _index.Find(parent)?.Node is PropertySyntax property && string.Equals(property.Name, "stream", StringComparison.Ordinal) &&
        WorkspaceReferenceMembers.Parents(entry, _index).Any(ancestor => ancestor.Node is CommandSyntax);
}
