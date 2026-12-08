// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

internal static class WorkspaceQueryToneRename
{
    internal static WorkspaceAuthoringResult Propose(ScreenplayWorkspace workspace, WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, WorkspaceRenameRequest request)
    {
        var tone = (QueryToneSyntax)target.Node;
        var owner = RequireOwner(index, target, tone, request);
        if (index.Entries.Count(entry => entry.Parent is null) != workspace.Documents.Length)
            throw new InvalidWorkspaceAuthoring("Every document must parse before references can be proven safe.");

        var bindings = new WorkspaceReferenceBindings(index);
        bindings.RequireNoCollisions(entry => entry.Handle == owner.Handle);
        var roots = index.Entries.Where(entry => entry.Parent is null).ToDictionary(entry => entry.Handle.Document, entry => WorkspaceSyntaxMutation.Json(entry.Node));
        var touched = new HashSet<DocumentId>();
        Replace(target, "field", request.NewName);
        foreach (var entry in index.Entries)
        {
            if (entry.Node is not ScreenColumnSyntax column || Replacement(tone, column.Property, request.NewName) is not { } renamed) continue;
            if (ColumnsQuery(index, entry, tone) is { } query && query.Handle == owner.Handle) Replace(entry, "property", renamed);
        }

        return new WorkspaceAuthoringTransaction(workspace, new Dictionary<SemanticAddress, SemanticAddress>(), touched).Propose(new()
        {
            ExpectedRevision = request.ExpectedRevision,
            ExpectedCatalogRevision = request.ExpectedCatalogRevision,
            ReleaseBaseline = request.ReleaseBaseline,
            Formatting = request.Formatting,
            Validation = request.Validation,
            Documents = [.. touched.Select(document => new ReplaceWorkspaceSyntaxDocument(document, WorkspaceSyntaxMutation.Syntax(roots[document])))]
        });

        void Replace(WorkspaceSyntaxEntry entry, string member, string value)
        {
            WorkspaceSyntaxMutation.Set(roots[entry.Handle.Document], $"{entry.Handle.Path}/{member}", value);
            touched.Add(entry.Handle.Document);
        }
    }

    static WorkspaceSyntaxEntry RequireOwner(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, QueryToneSyntax tone, WorkspaceRenameRequest request)
    {
        var owner = target.Parent is { } parent ? index.Find(parent) : null;
        if (owner?.Node is not QuerySyntax || tone.Field != request.ExpectedName || !IsToneIdentifier(request.NewName))
            throw new InvalidWorkspaceAuthoring("The current tone field and a new lower-case field identifier are required.");
        return owner;
    }

    static bool IsToneIdentifier(string name) => WorkspaceRefactoring.Identifier(name) && (name[0] == '_' || char.IsAsciiLetterLower(name[0]));

    static WorkspaceSyntaxEntry? ColumnsQuery(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry column, QueryToneSyntax tone)
    {
        if (column.Parent is not { } parent || index.Find(parent) is not { Node: ScreenTableSyntax table } tableEntry) return null;
        for (var ancestor = tableEntry; ancestor.Parent is { } root && index.Find(root) is { } context; ancestor = context)
        {
            var sources = index.Entries.Where(entry => entry.Parent == context.Handle && entry.Node is ScreenDataSyntax data && data.Type.Name == table.Target).ToArray();
            if (sources.Length == 0) continue;
            return ResolveColumnsQuery(index, sources, tone);
        }
        return null;
    }

    static WorkspaceSyntaxEntry? ResolveColumnsQuery(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry[] sources, QueryToneSyntax tone)
    {
        var queries = sources.Select(source => WorkspaceReferenceBindings.ResolveQuery(((ScreenDataSyntax)source.Node).Query, source, index)).ToArray();
        if (queries.All(query => query is not null && query.Handle == queries[0]?.Handle)) return queries[0];
        if (queries.Any(query => query?.Node is QuerySyntax declaration && declaration.Tones.Contains(tone)))
            throw new InvalidWorkspaceAuthoring("Cannot prove the query for a status column with multiple data sources.");
        return null;
    }

    static string? Replacement(QueryToneSyntax tone, string property, string name)
    {
        if (property == tone.Field) return name;

        return property == tone.ToneField ? name + "Tone" : null;
    }
}
