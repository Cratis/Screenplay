// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceRefactoring
{
    internal WorkspaceRenameOccurrences FindOccurrences(WorkspaceOccurrenceRequest request)
    {
        if (request.ExpectedRevision != workspace.Revision) return OccurrencesRefused("The rename has a stale workspace revision.");
        var index = WorkspaceSyntaxIndex.Create(workspace);
        if (request.Target is { } handle)
        {
            if (request.Path is not null || request.Line is not null || request.Column is not null)
                return OccurrencesRefused("Select either a declaration handle or a source position.");
            return index.Find(handle) is { } target
                ? PlanOccurrences(index, target, request.ReleaseBaseline, ProbeName())
                : OccurrencesRefused("No current declaration matches the handle.");
        }

        if (request.Path is null || request.Line is not > 0 || request.Column is not > 0)
            return OccurrencesRefused("A source position requires a document path, line and column.");
        var document = workspace.Documents.FirstOrDefault(document => document.Path == request.Path);
        if (document is null) return OccurrencesRefused("No current document matches the path.");
        return ReadPosition(index, new(document, request.Line.Value, request.Column.Value), request.ReleaseBaseline);
    }

    static WorkspaceRenameOccurrences OccurrencesRefused(string reason, WorkspaceOccurrenceTarget? target = null, ImmutableArray<WorkspaceOccurrenceTarget> candidates = default) =>
        new(target, [], new(false, reason), candidates.IsDefault ? [] : candidates);

    static WorkspaceOccurrenceTarget DescribeOccurrenceTarget(WorkspaceSyntaxEntry entry) => new(entry.Handle, entry.RenameName ?? string.Empty, entry.Kind, entry.Address);

    static string IdentifierMember(WorkspaceSyntaxEntry entry) => entry.Node is QueryToneSyntax or QueryComputedFieldSyntax ? "field" : "name";

    static bool ContainsColumn(WorkspaceSourceSpan span, OccurrencePosition position) =>
        span.Line == position.Line && span.Column <= position.Column && position.Column < span.Column + span.TextLength;

    static bool Selectable(SyntaxNode node) => SupportsRename(node) || node is PropertySyntax or QueryToneSyntax or ScreenSyntax or ConstraintSyntax or SystemSyntax or AbilitySyntax;

    static IEnumerable<WorkspaceSyntaxEntry> ReferenceTargets(WorkspaceReferenceBinding binding, WorkspaceSyntaxIndex index, int segment, int segments)
    {
        foreach (var declaration in binding.Target is { } target ? [target] : binding.Candidates ?? [])
        {
            if (declaration.Entry is not { } entry) continue;
            if (segment == segments - 1)
            {
                yield return entry;
                continue;
            }

            if (RenameQualifiers(entry, index).Reverse().ElementAtOrDefault(segments - segment - 2) is { } ancestor) yield return ancestor;
        }
    }

    static IEnumerable<WorkspaceSyntaxEntry> RenameQualifiers(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index) =>
        Ancestors(entry, index).Where(ancestor => ancestor.Node is ModuleSyntax or FeatureSyntax or SliceSyntax).Reverse();

    static IEnumerable<WorkspaceSyntaxEntry> BoundTargets(WorkspaceSyntaxIndex index, OccurrencePosition position, WorkspaceTriviaPrinter locator, string token, string? rehearsalToken)
    {
        var bindings = new WorkspaceReferenceBindings(index, includeStreamIdParts: true, includeScreenRenameReferences: true);
        return from binding in bindings.Bindings
               let reference = binding.Reference
               where reference.Entry.Handle.Document == position.Document.Id && (reference.Text.Split('.').Contains(token, StringComparer.Ordinal) || (rehearsalToken is not null && reference.Text == rehearsalToken))
               from hit in locator.LocateIdentifier(reference.Path, reference.Text)
               let segment = SegmentAt(reference.Text, hit.Span, position)
               where segment >= 0
               from entry in ReferenceTargets(binding, index, segment, reference.Text.AsSpan().Count('.') + 1)
               select entry;
    }

    static int SegmentAt(string text, WorkspaceSourceSpan span, OccurrencePosition position)
    {
        if (!ContainsColumn(span, position)) return -1;
        var offset = position.Column - span.Column;
        return offset < text.Length && text[offset] != '.' ? text.AsSpan(0, offset).Count('.') : -1;
    }

    // A rehearsal name may contain hyphens; the plain token stops at them, so a rehearsal is also matched by this wider token.
    static string? RehearsalTokenAt(OccurrencePosition position)
    {
        var token = WorkspaceSourceTokenizer.Tokenize(position.Document).Tokens.FirstOrDefault(token => token.Kind == WorkspaceSourceTokenKind.Text && ContainsColumn(token.Span, position));
        if (token is null) return null;
        var text = token.Text;
        var offset = position.Column - token.Span.Column;
        static bool NameCharacter(char character) => char.IsLetterOrDigit(character) || character is '_' or '-';
        if (!NameCharacter(text[offset])) return null;
        var start = offset;
        var end = offset + 1;
        while (start > 0 && NameCharacter(text[start - 1])) start--;
        while (end < text.Length && NameCharacter(text[end])) end++;
        return text[start..end];
    }

    static string? TokenAt(OccurrencePosition position)
    {
        var token = WorkspaceSourceTokenizer.Tokenize(position.Document).Tokens.FirstOrDefault(token => token.Kind == WorkspaceSourceTokenKind.Text && ContainsColumn(token.Span, position));
        if (token is null) return null;
        var text = token.Text;
        var offset = position.Column - token.Span.Column;
        static bool IdentifierCharacter(char character) => char.IsLetterOrDigit(character) || character == '_';
        if (!IdentifierCharacter(text[offset])) return null;
        var start = offset;
        var end = offset + 1;
        while (start > 0 && IdentifierCharacter(text[start - 1])) start--;
        while (end < text.Length && IdentifierCharacter(text[end])) end++;
        return text[start..end];
    }

    static string? NamedBy(WorkspaceSyntaxEntry entry, string token, string? rehearsalToken) =>
        entry.RenameName == token ? token : RehearsalNamedBy(entry, rehearsalToken);

    static string? RehearsalNamedBy(WorkspaceSyntaxEntry entry, string? rehearsalToken) =>
        entry.Node is RehearsalSyntax && rehearsalToken is not null && entry.RenameName == rehearsalToken ? rehearsalToken : null;

    static bool HasPosition(WorkspaceOccurrence occurrence, OccurrencePosition position) => occurrence.DocumentId == position.Document.Id &&
        occurrence.Line == position.Line && occurrence.Column <= position.Column && position.Column < occurrence.Column + occurrence.Length;

    static WorkspaceRenameOccurrences Ambiguous(IEnumerable<WorkspaceOccurrenceTarget> targets) =>
        OccurrencesRefused("More than one rename target matches this source position.", candidates: [.. targets]);

    WorkspaceRenameOccurrences ReadPosition(WorkspaceSyntaxIndex index, OccurrencePosition position, ReleaseBaselineRead? baseline)
    {
        const string none = "No rename target at this source position.";
        var rehearsalToken = RehearsalTokenAt(position);
        if ((TokenAt(position) ?? rehearsalToken) is not { } token) return OccurrencesRefused(none);
        var entries = index.Entries.Where(entry => entry.Handle.Document == position.Document.Id).ToArray();
        var locator = WorkspaceTriviaPrinter.ForLocations(position.Document, entries);
        var declarations = entries.Where(entry => Selectable(entry.Node) && NamedBy(entry, token, rehearsalToken) is { } name &&
            locator.LocateIdentifier($"{entry.Handle.Path}/{IdentifierMember(entry)}", name).Any(hit => ContainsColumn(hit.Span, position)));
        var selected = declarations.Concat(BoundTargets(index, position, locator, token, rehearsalToken)).DistinctBy(entry => (entry.Address, Handle: entry.Address is null ? entry.Handle : null)).ToArray();
        if (selected.Length == 1)
        {
            var report = PlanOccurrences(index, selected[0], baseline, ProbeName());
            return !report.Rename.Available || report.Occurrences.Any(occurrence => HasPosition(occurrence, position)) ? report : OccurrencesRefused(none);
        }

        if (selected.Length > 1) return Ambiguous(selected.Select(DescribeOccurrenceTarget));

        return ReadRenameSpecificPosition(index, position, baseline, token, rehearsalToken);
    }

    WorkspaceRenameOccurrences ReadRenameSpecificPosition(WorkspaceSyntaxIndex index, OccurrencePosition position, ReleaseBaselineRead? baseline, string token, string? rehearsalToken)
    {
        // Tone columns and provide context paths are not general reference bindings.
        // Spelling only shortlists possible plans; a patch is the proof.
        var probe = ProbeName();
        var matches = index.Entries.Where(entry => Selectable(entry.Node) &&
                (NamedBy(entry, token, rehearsalToken) is not null || (entry.Node is QueryToneSyntax tone && tone.ToneField == token)))
            .DistinctBy(entry => (entry.Address, Handle: entry.Address is null ? entry.Handle : null))
            .Select(entry => PlanOccurrences(index, entry, baseline, probe))
            .Where(report => report.Occurrences.Any(occurrence => HasPosition(occurrence, position))).ToArray();
        return matches.Length switch
        {
            0 => OccurrencesRefused("No rename target at this source position."),
            1 => matches[0],
            _ => Ambiguous(matches.Select(report => report.Target!))
        };
    }

    string ProbeName()
    {
        var candidate = "screenplayRenameProbe";
        var suffix = 0;
        while (workspace.Documents.Any(document => document.Text.Contains(candidate, StringComparison.OrdinalIgnoreCase)))
            candidate = string.Create(CultureInfo.InvariantCulture, $"screenplayRenameProbe{++suffix}");
        return candidate;
    }

    WorkspaceRenameOccurrences PlanOccurrences(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry entry, ReleaseBaselineRead? baseline, string probe)
    {
        var target = DescribeOccurrenceTarget(entry);
        try
        {
            var (plan, refusal) = PlanRename(index, new()
            {
                ExpectedRevision = workspace.Revision,
                ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
                Target = target.Handle,
                ExpectedName = target.Name,
                NewName = probe,
                ReleaseBaseline = baseline
            });
            if (refusal is not null) return OccurrencesRefused(refusal.Conflicts[0].Message, target);
            var sites = LocateOccurrences(index, entry, plan!);
            return new(target, sites, new(true), []);
        }
        catch (Exception exception) when (exception is InvalidWorkspaceAuthoring or InvalidSemanticContract)
        {
            return OccurrencesRefused(exception.Message, target);
        }
    }

    ImmutableArray<WorkspaceOccurrence> LocateOccurrences(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, RenamePlan plan)
    {
        var sinks = WorkspaceSinks.For(index, plan.Documents.Select(edit => ((DocumentId?)edit.Document, edit.Syntax)));
        var entries = index.Entries.ToDictionary(entry => (entry.Handle.Document, entry.Handle.Path));
        var occurrences = from edit in plan.Documents
                          let document = workspace.Documents.Single(document => document.Id == edit.Document)
                          from identifier in WorkspaceTriviaPrinter.LocateIdentifierPatches(document, edit.Syntax, index.Placement(document), index.StreamCandidates, sinks)
                          let owner = entries.GetValueOrDefault((document.Id, identifier.Path[..identifier.Path.LastIndexOf('/')]))
                          let declaration = owner is not null && (IsRenameTarget(target, owner) || (target.Node is ProvideSyntax && owner.Node is ProvideSyntax))
                          orderby document.Path.Value ascending, identifier.Span.Line, identifier.Span.Column, declaration descending
                          select new WorkspaceOccurrence(
                              document.Id,
                              document.Path,
                              identifier.Span.Line,
                              identifier.Span.Column,
                              identifier.Span.TextLength,
                              declaration ? WorkspaceOccurrenceRole.Declaration : WorkspaceOccurrenceRole.Reference);
        return [.. occurrences.DistinctBy(occurrence => (occurrence.DocumentId, occurrence.Line, occurrence.Column, occurrence.Length))];
    }

    sealed record OccurrencePosition(WorkspaceDocument Document, int Line, int Column);
}
