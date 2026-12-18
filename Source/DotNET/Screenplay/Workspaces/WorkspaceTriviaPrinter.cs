// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceTriviaPrinter(WorkspaceDocument original, Dictionary<string, SyntaxNode> originals, ILookup<int, WorkspaceSourceToken> tokensByLine)
{
    internal static WorkspaceDocument Print(WorkspaceDocument original, ApplicationSyntax intended, PlayPlacement? placement = null, bool validatePlacement = true, CommandStreamCandidates? candidates = null, WorkspaceSinks? sinks = null, bool isRename = false)
    {
        var compiler = new ScreenplayCompiler();
        var documentPlacement = placement ?? PlayPlacement.Document;
        intended = WorkspaceSinks.Resolve(intended, sinks?.Intended);
        var unresolved = Parse(compiler, original, documentPlacement, candidates);
        var parsed = WorkspaceSinks.Resolve(unresolved, sinks?.Original);
        if (!parsed.Success || parsed.Value is null)
        {
            throw new InvalidWorkspaceAuthoring($"Cannot preserve trivia in unparseable document '{original.Path}'.");
        }

        var candidate = PatchDocument(original, parsed.Value, intended, isRename);
        if (validatePlacement)
        {
            var reparsedUnresolved = Parse(compiler, candidate, documentPlacement, candidates);
            Validate(WorkspaceSinks.Resolve(reparsedUnresolved, sinks?.Intended), intended, original);
        }

        return candidate;
    }

    static CompilationResult<ApplicationSyntax> Parse(ScreenplayCompiler compiler, WorkspaceDocument document, PlayPlacement placement, CommandStreamCandidates? candidates) =>
        candidates is null ? compiler.Parse(document.Text, document.Path.Value, placement) : compiler.ParseWithCandidates(document.Text, document.Path.Value, placement, candidates);

    static void Validate(CompilationResult<ApplicationSyntax> reparsed, ApplicationSyntax intended, WorkspaceDocument original)
    {
        if (!ReparsesAsIntended(reparsed, intended))
        {
            throw new InvalidWorkspaceAuthoring($"Trivia-preserving patches in '{original.Path}' did not reparse to the intended AST. Use explicit CanonicalizeTouchedDocuments or coordinated typed edits.");
        }
    }

    static bool ReparsesAsIntended(CompilationResult<ApplicationSyntax> reparsed, ApplicationSyntax intended) =>
        reparsed is { Success: true, Value: { } value } && SyntaxJson.StructurallyEqual(intended, value);

    static WorkspaceDocument PatchDocument(WorkspaceDocument original, ApplicationSyntax parsed, ApplicationSyntax intended, bool isRename)
    {
        var entries = WorkspaceSyntaxIndex.ForSyntax(parsed, SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("trivia")));
        var changes = new WorkspaceTriviaChanges(entries, isRename).Find(WorkspaceSyntaxMutation.Json(parsed), WorkspaceSyntaxMutation.Json(intended));
        var originals = entries.ToDictionary(entry => entry.Handle.Path, entry => entry.Node, StringComparer.Ordinal);
        var intendedNodes = changes.Any(change => change.Kind != WorkspaceTriviaChangeKind.Identifier)
            ? WorkspaceSyntaxIndex.ForSyntax(intended, SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("trivia"))).ToDictionary(entry => entry.Handle.Path, entry => entry.Node, StringComparer.Ordinal)
            : [];
        var tokensByLine = WorkspaceSourceTokenizer.Tokenize(original).Tokens.Where(token => token.Kind == WorkspaceSourceTokenKind.Text).ToLookup(token => token.Span.Line);
        var printer = new WorkspaceTriviaPrinter(original, originals, tokensByLine);
        var patches = printer.OrderedPatches(changes, intendedNodes, intended.SourceOptions.NumericMode);
        printer.CheckOverlaps(patches);
        return printer.ApplyPatches(patches);
    }

    static bool RemovingEventPin(EventSyntax before, EventSyntax after) => before.Id is not null && after.Id is null;

    static Patch RemoveEventPin(WorkspaceSourceToken[] line)
    {
        if (line.Any(value => value.Kind == WorkspaceSourceTokenKind.Comment))
        {
            // Keep a trailing comment on its original line, exactly once.
            var token = line.Single(value => value.Kind == WorkspaceSourceTokenKind.Text);
            return new(token.Span.ByteOffset, token.Span.ByteLength, []);
        }

        var start = line[0].Span.ByteOffset;
        var end = line[^1].Span;
        return new(start, end.ByteOffset + end.ByteLength - start, []);
    }

    static string ChildIndentation(IReadOnlyList<WorkspaceSourceToken> tokens, int line, string indentation)
    {
        var fallback = indentation + "  ";
        var next = tokens.FirstOrDefault(value => value.Span.Line > line && value.Kind == WorkspaceSourceTokenKind.Text);
        return next is not null && next.Span.Column > indentation.Length + 1
            ? FindIndentation(tokens.Where(value => value.Span.Line == next.Span.Line)) ?? fallback
            : fallback;
    }

    static string? FindIndentation(IEnumerable<WorkspaceSourceToken> tokens) =>
        tokens.FirstOrDefault(value => value.Kind == WorkspaceSourceTokenKind.Indentation)?.Text;

    // An inline event's declaration and production share one authored identifier.
    // Coalesce only byte-identical edits; conflicting or partial overlaps still fail closed.
    Patch[] OrderedPatches(IEnumerable<WorkspaceTriviaChange> changes, Dictionary<string, SyntaxNode> intendedNodes, NumericMode mode) =>
        changes.SelectMany(change => change.Kind == WorkspaceTriviaChangeKind.Identifier
            ? IdentifierPatches(change)
            : [SpanPatch(change, originals[change.Path], intendedNodes.GetValueOrDefault(change.Path), mode)])
            .DistinctBy(patch => (patch.Offset, patch.Length, Convert.ToHexString(patch.Bytes)))
            .OrderByDescending(patch => patch.Offset).ToArray();

    void CheckOverlaps(Patch[] patches)
    {
        var previousStart = original.Bytes.Length;
        foreach (var patch in patches)
        {
            if (patch.Offset + patch.Length > previousStart)
            {
                throw new InvalidWorkspaceAuthoring($"Overlapping identifier spans in '{original.Path}'. No source was changed.");
            }

            previousStart = patch.Offset;
        }
    }

    WorkspaceDocument ApplyPatches(Patch[] patches)
    {
        // Copy each unchanged range once rather than shifting the document for every edit.
        using var bytes = new MemoryStream();
        var start = 0;
        for (var index = patches.Length - 1; index >= 0; index--)
        {
            var patch = patches[index];
            bytes.Write(original.Bytes.AsSpan(start, patch.Offset - start));
            bytes.Write(patch.Bytes);
            start = patch.Offset + patch.Length;
        }

        bytes.Write(original.Bytes.AsSpan(start..));
        return WorkspaceDocument.Create(original.Id, original.StableKey, original.Path, bytes.ToArray());
    }

    Patch SpanPatch(WorkspaceTriviaChange change, SyntaxNode before, SyntaxNode? after, NumericMode mode) => (change.Kind, before, after) switch
    {
        (WorkspaceTriviaChangeKind.ImplementationHint, ImplementationHintSyntax hint, ImplementationHintSyntax replacement) => HintPatch(change, hint, replacement),
        (WorkspaceTriviaChangeKind.EventPin, EventSyntax declaration, EventSyntax changed) => EventPinPatch(declaration, changed),
        _ => ExpressionPatch(change, before, after, mode)
    };

    Patch ExpressionPatch(WorkspaceTriviaChange change, SyntaxNode before, SyntaxNode? after, NumericMode mode)
    {
        var (start, length, text) = (change.Kind, before, after) switch
        {
            (WorkspaceTriviaChangeKind.LiteralValue, LiteralExpressionSyntax literal, LiteralExpressionSyntax replacement) =>
                (literal.RawLocation!, literal.RawLength!.Value, ScreenplaySyntaxText.Expression(replacement, mode)),
            (WorkspaceTriviaChangeKind.MappingSource, PropertyMappingSyntax mapping, PropertyMappingSyntax replacement) =>
                (mapping.SourceLocation!, mapping.SourceLength!.Value, ScreenplaySyntaxText.Expression(replacement.Source, mode)),
            (WorkspaceTriviaChangeKind.Mapping, PropertyMappingSyntax mapping, PropertyMappingSyntax replacement) when mapping.SourceLocation!.Line == mapping.Location.Line =>
                (mapping.Location, mapping.SourceLocation.Column - mapping.Location.Column + mapping.SourceLength!.Value, $"{replacement.Property} = {ScreenplaySyntaxText.Expression(replacement.Source, mode)}"),
            _ => throw Unsupported(change.Path)
        };
        var range = WorkspaceSourceRanges.Bytes([.. tokensByLine[start.Line]], start, length) ?? throw Unsupported(change.Path);
        return new(range.Offset, range.Length, Encoding.UTF8.GetBytes(text));
    }

    Patch HintPatch(WorkspaceTriviaChange change, ImplementationHintSyntax hint, ImplementationHintSyntax replacement)
    {
        var token = tokensByLine[hint.Location.Line].SingleOrDefault() ?? throw Unsupported(change.Path);
        var first = token.Text.IndexOf('"');
        var last = token.Text.LastIndexOf('"');
        if (first < 0 || last <= first) throw Unsupported(change.Path);
        if (StringLiteral.Unescape(token.Text[(first + 1)..last]) != hint.Text) throw Unsupported(change.Path);

        return new(
            token.Span.ByteOffset + Encoding.UTF8.GetByteCount(token.Text.AsSpan(0, first)),
            Encoding.UTF8.GetByteCount(token.Text.AsSpan(first, last - first + 1)),
            Encoding.UTF8.GetBytes(StringLiteral.Quote(replacement.Text)));
    }

    Patch EventPinPatch(EventSyntax before, EventSyntax after)
    {
        var tokens = WorkspaceSourceTokenizer.Tokenize(original).Tokens;
        if (RemovingEventPin(before, after) && before.DirectiveLocations.TryGetValue("id", out var location))
        {
            return RemoveEventPin(tokens.Where(value => value.Span.Line == location.Line).ToArray());
        }
        if (before.Id is not null || after.Id is null) throw Unsupported("event/id");

        return InsertEventPin(tokens, before.Location.Line, after.Id);
    }

    Patch InsertEventPin(IReadOnlyList<WorkspaceSourceToken> tokens, int line, string id)
    {
        var header = tokens.Where(value => value.Span.Line == line).ToArray();
        var ending = header.LastOrDefault(value => value.Kind == WorkspaceSourceTokenKind.LineEnding);
        var indentation = FindIndentation(header) ?? string.Empty;
        var childIndentation = ChildIndentation(tokens, line, indentation);
        var newline = ending?.Text ?? "\n";
        var text = (ending is null ? newline : string.Empty) + childIndentation + "id " + StringLiteral.Quote(id) + newline;
        return new(ending is null ? original.Bytes.Length : ending.Span.ByteOffset + ending.Span.ByteLength, 0, Encoding.UTF8.GetBytes(text));
    }

    InvalidWorkspaceAuthoring Unsupported(string path) =>
        new($"No unique supported identifier, literal or mapping span for '{original.Path}:{path}'. Choose explicit CanonicalizeTouchedDocuments; no trivia was discarded.");

    readonly record struct Patch(int Offset, int Length, byte[] Bytes);
}
