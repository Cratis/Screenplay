// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Reflection;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Workspaces;

/// <summary>
/// Renames a query's computed day difference: its declaration and the screen columns, summary fields, provision
/// mappings and specification results that read it from the declaring query. A use whose query cannot be proven, or
/// a name another field of the same query or its read model already holds, refuses the rename.
/// </summary>
internal static class WorkspaceComputedFieldRename
{
    // A declared name, such as a command argument, is not a read of the query's field.
    static readonly Dictionary<Type, PropertyInfo[]> _textMembers = SyntaxKinds.All.ToDictionary(
        descriptor => descriptor.Type,
        descriptor => descriptor.Members.Where(member => member.Type == typeof(string) && member.Property.Name != "Name").Select(member => member.Property).ToArray());

    internal static ImmutableArray<ReplaceWorkspaceSyntaxDocument> Plan(ScreenplayWorkspace workspace, WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, WorkspaceRenameRequest request)
    {
        var field = (QueryComputedFieldSyntax)target.Node;
        var owner = RequireOwner(index, target, field, request);
        if (index.Entries.Count(entry => entry.Parent is null) != workspace.Documents.Length)
            throw new InvalidWorkspaceAuthoring("Every document must parse before references can be proven safe.");

        RequireNoCollision(index, owner, field, request.NewName);
        RequireNoUnprovenUse(index, owner, field);
        var roots = index.Entries.Where(entry => entry.Parent is null).ToDictionary(entry => entry.Handle.Document, entry => WorkspaceSyntaxMutation.Json(entry.Node));
        var touched = new HashSet<DocumentId>();
        Replace(target, "field", request.NewName);
        foreach (var (entry, member) in Uses(index, field.Field))
        {
            if (Reads(index, entry, owner, field) == true) Replace(entry, member, request.NewName);
        }

        return [.. touched.Select(document => new ReplaceWorkspaceSyntaxDocument(document, WorkspaceSyntaxMutation.Syntax(roots[document])))];

        void Replace(WorkspaceSyntaxEntry entry, string member, string value)
        {
            WorkspaceSyntaxMutation.Set(roots[entry.Handle.Document], $"{entry.Handle.Path}/{member}", value);
            touched.Add(entry.Handle.Document);
        }
    }

    static IEnumerable<(WorkspaceSyntaxEntry Entry, string Member)> Uses(WorkspaceSyntaxIndex index, string field) =>
        from entry in index.Entries
        let member = entry.Node switch
        {
            ScreenColumnSyntax column when column.Property == field => "property",
            ScreenFieldSyntax summary when summary.Property == field => "property",
            ScreenProvisionMappingSyntax mapping when mapping.Path == field => "path",
            PropertyMappingSyntax result when result.Property == field && Parent(index, entry)?.Node is SpecificationQueryResultSyntax => "property",
            _ => null
        }
        where member is not null
        select (entry, member);

    // True when the use reads the declaring query, false when it provably reads something else, null when neither can be proven.
    static bool? Reads(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry use, WorkspaceSyntaxEntry owner, QueryComputedFieldSyntax field)
    {
        var query = use.Node switch
        {
            ScreenProvisionMappingSyntax => Resolve(Parent(index, use), ((ScreenProvisionSyntax)Parent(index, use)!.Node).Query),
            PropertyMappingSyntax => ResultQuery(index, use),
            _ => WorkspaceQueryToneRename.ColumnsQuery(index, use, candidate => candidate.ComputedFields.Any(declared => declared.Field == field.Field))
        };
        if (query is not null) return query.Handle == owner.Handle;

        // A table or summary over another type reads this query only through a provision, which is checked on its own.
        return WorkspaceQueryToneRename.Target(Parent(index, use)?.Node) is { } target && target != ((QuerySyntax)owner.Node).ReturnType.Name ? false : null;

        WorkspaceSyntaxEntry? Resolve(WorkspaceSyntaxEntry? entry, string reference) => entry is null ? null : WorkspaceReferenceBindings.ResolveQuery(reference, entry, index);
    }

    static WorkspaceSyntaxEntry? ResultQuery(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry use)
    {
        for (var current = Parent(index, use); current is not null; current = Parent(index, current))
        {
            var reference = current.Node switch
            {
                SpecificationQuerySyntax asserted => asserted.Query,
                SpecificationSyntax specification => specification.WhenQuery?.Query,
                _ => null
            };
            if (reference is not null) return WorkspaceReferenceBindings.ResolveQuery(reference, current, index);
        }

        return null;
    }

    static void RequireNoUnprovenUse(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry owner, QueryComputedFieldSyntax field)
    {
        var uses = Uses(index, field.Field).Select(use => use.Entry).ToArray();
        var known = uses.Select(use => use.Handle).ToHashSet();
        var unproven = uses.FirstOrDefault(use => Reads(index, use, owner, field) is null) ??
            index.Entries.FirstOrDefault(entry => !known.Contains(entry.Handle) &&
                (ReadsThroughProvision(index, entry, owner, field.Field) || ReadsAsText(index, entry, field.Field)));
        if (unproven is not null)
            throw new InvalidWorkspaceAuthoring($"Cannot rename computed field '{field.Field}': line {unproven.Location.Line} may read it and is not rewritten by this rename. Rename the declaration and its uses together with explicit edits.");
    }

    // A provision without a mapping pairs the fields of the need and the query by name.
    static bool ReadsThroughProvision(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry owner, string field)
    {
        if (entry.Node is not ScreenProvisionSyntax provision || provision.Mappings.Any(mapping => mapping.Field == field)) return false;
        if (WorkspaceReferenceBindings.ResolveQuery(provision.Query, entry, index) is { } query && query.Handle != owner.Handle) return false;

        // An adopted screen or need that cannot be resolved may read the field.
        if (Parent(index, entry) is not { Node: UsesScreenSyntax uses } adoption ||
            WorkspaceReferenceBindings.ResolveScreen(uses.Screen, adoption, index) is not { Node: ScreenSyntax screen } ||
            ScreenAdoptionValidator.Needs(screen).FirstOrDefault(candidate => candidate.Name == provision.Need) is not { } need)
        {
            return true;
        }

        return ScreenAdoptionValidator.Reads(screen, need).Contains(field, StringComparer.Ordinal) ||
            index.Entries.Any(candidate => candidate.Node is ShapeSyntax shape && shape.Name == need.Type.Name && shape.Properties.Any(property => property.Name == field));
    }

    // Guards, action arguments, row clicks, bindings and expressions hold a field as text: a bare or dotted path in a
    // screen, or an item path wherever a behavior or form is declared. Inline code may read it in any casing. A stat
    // and a binding name what they read, also in an outlet or template outside every screen.
    static bool ReadsAsText(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry entry, string field)
    {
        var inScreen = InScreen(index, entry);
        if (entry.Node is CodeBlockSyntax code)
            return inScreen && Regex.IsMatch(code.Code, $@"\b{Regex.Escape(field)}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        if (entry.Node is OutletStatSyntax stat) return stat.Field == field;
        if (entry.Node is UiBindingSyntax) inScreen = true;

        return _textMembers.TryGetValue(entry.Node.GetType(), out var members) &&
            members.Select(member => member.GetValue(entry.Node)).OfType<string>().Any(text =>
                (inScreen || text.StartsWith("item.", StringComparison.Ordinal)) && text.Split('.').Contains(field, StringComparer.Ordinal));
    }

    static bool InScreen(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry entry)
    {
        for (var current = Parent(index, entry); current is not null; current = Parent(index, current))
        {
            if (current.Node is ScreenSyntax) return true;
        }

        return false;
    }

    static WorkspaceSyntaxEntry? Parent(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry entry) => entry.Parent is { } parent ? index.Find(parent) : null;

    static WorkspaceSyntaxEntry RequireOwner(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, QueryComputedFieldSyntax field, WorkspaceRenameRequest request)
    {
        var owner = target.Parent is { } parent ? index.Find(parent) : null;
        if (owner?.Node is not QuerySyntax || field.Field != request.ExpectedName || !IsFieldIdentifier(request.NewName))
            throw new InvalidWorkspaceAuthoring("The current computed field and a new lower-case field identifier are required.");
        return owner;
    }

    static bool IsFieldIdentifier(string name) => WorkspaceRefactoring.Identifier(name) && (name[0] == '_' || char.IsAsciiLetterLower(name[0]));

    // The read model's own properties and the query's tones (and their companion) cannot share the name, nor can another computed field.
    static void RequireNoCollision(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry owner, QueryComputedFieldSyntax field, string name)
    {
        var query = (QuerySyntax)owner.Node;
        var readModelNames = index.Entries.Where(entry => entry.Node is ReadModelSyntax model && model.Name == query.ReturnType.Name)
            .SelectMany(entry => ((ReadModelSyntax)entry.Node).Properties.Select(property => property.Name));
        var taken = readModelNames
            .Concat(query.Tones.SelectMany(tone => new[] { tone.Field, tone.ToneField }))
            .Concat(query.ComputedFields.Where(other => other.Field != field.Field).Select(other => other.Field));
        if (taken.Contains(name))
            throw new InvalidWorkspaceAuthoring($"Cannot rename computed field '{field.Field}' to '{name}': the name is already a read model field, tone or computed field of this query.");
    }
}
