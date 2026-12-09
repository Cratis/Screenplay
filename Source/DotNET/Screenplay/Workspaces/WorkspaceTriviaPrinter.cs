// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Workspaces;

static class WorkspaceTriviaPrinter
{
    internal static WorkspaceDocument Print(WorkspaceDocument original, ApplicationSyntax intended, PlayPlacement? placement = null, bool validatePlacement = true, CommandStreamCandidates? candidates = null, WorkspaceSinks? sinks = null)
    {
        var compiler = new ScreenplayCompiler();
        intended = WorkspaceSinks.Resolve(intended, sinks?.Intended);
        var unresolved = candidates is null ? compiler.Parse(original.Text, original.Path.Value, placement ?? PlayPlacement.Document)
            : compiler.ParseWithCandidates(original.Text, original.Path.Value, placement ?? PlayPlacement.Document, candidates);
        var parsed = WorkspaceSinks.Resolve(unresolved, sinks?.Original);
        if (!parsed.Success || parsed.Value is null)
        {
            throw new InvalidWorkspaceAuthoring($"Cannot preserve trivia in unparseable document '{original.Path}'.");
        }

        var entries = WorkspaceSyntaxIndex.ForSyntax(parsed.Value, SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("trivia")));
        var changes = new WorkspaceTriviaChanges(entries).Find(WorkspaceSyntaxMutation.Json(parsed.Value), WorkspaceSyntaxMutation.Json(intended));
        var originals = entries.ToDictionary(entry => entry.Handle.Path, entry => entry.Node, StringComparer.Ordinal);
        var intendedNodes = changes.Any(change => change.Kind != WorkspaceTriviaChangeKind.Identifier)
            ? WorkspaceSyntaxIndex.ForSyntax(intended, SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("trivia"))).ToDictionary(entry => entry.Handle.Path, entry => entry.Node, StringComparer.Ordinal)
            : [];
        var tokensByLine = WorkspaceSourceTokenizer.Tokenize(original).Tokens.Where(token => token.Kind == WorkspaceSourceTokenKind.Text).ToLookup(token => token.Span.Line);

        // An inline event's declaration and production share one authored identifier.
        // Coalesce only byte-identical edits; conflicting or partial overlaps still fail closed.
        var patches = changes.SelectMany(change => change.Kind == WorkspaceTriviaChangeKind.Identifier
            ? IdentifierPatches(original, originals, tokensByLine, change)
            : [SpanPatch(original, tokensByLine, change, originals[change.Path], intendedNodes.GetValueOrDefault(change.Path), intended.SourceOptions.NumericMode)])
            .DistinctBy(patch => (patch.Offset, patch.Length, Convert.ToHexString(patch.Bytes)))
            .OrderByDescending(patch => patch.Offset).ToArray();
        var previousStart = original.Bytes.Length;
        foreach (var patch in patches)
        {
            if (patch.Offset + patch.Length > previousStart)
            {
                throw new InvalidWorkspaceAuthoring($"Overlapping identifier spans in '{original.Path}'. No source was changed.");
            }

            previousStart = patch.Offset;
        }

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
        var candidate = WorkspaceDocument.Create(original.Id, original.StableKey, original.Path, bytes.ToArray());
        if (validatePlacement)
        {
            var reparsedUnresolved = candidates is null ? compiler.Parse(candidate.Text, candidate.Path.Value, placement ?? PlayPlacement.Document)
                : compiler.ParseWithCandidates(candidate.Text, candidate.Path.Value, placement ?? PlayPlacement.Document, candidates);
            var reparsed = WorkspaceSinks.Resolve(reparsedUnresolved, sinks?.Intended);
            if (!reparsed.Success || reparsed.Value is null || !SyntaxJson.StructurallyEqual(intended, reparsed.Value))
            {
                throw new InvalidWorkspaceAuthoring($"Trivia-preserving patches in '{original.Path}' did not reparse to the intended AST. Use explicit CanonicalizeTouchedDocuments or coordinated typed edits.");
            }
        }

        return candidate;
    }

    static IEnumerable<(int Offset, int Length, byte[] Bytes)> IdentifierPatches(
        WorkspaceDocument original,
        Dictionary<string, SyntaxNode> originals,
        ILookup<int, WorkspaceSourceToken> tokensByLine,
        WorkspaceTriviaChange change)
    {
        var ownerPath = change.Path[..change.Path.LastIndexOf('/')];
        if (change.Path.EndsWith("/name", StringComparison.Ordinal) && originals.GetValueOrDefault(ownerPath) is { } owner &&
            owner is ModuleSyntax { IsPlacement: true } or FeatureSyntax { IsPlacement: true })
        {
            // Placement ancestors have no authored token. A placed module can also absorb one or more
            // explicit restatements of its header; patch those actual headers, never the synthetic location.
            if (owner is ModuleSyntax module)
            {
                foreach (var location in module.DirectiveLocations.Where(pair => pair.Key.StartsWith(DirectiveLocationKeys.PlacementHeaderPrefix, StringComparison.Ordinal)).Select(pair => pair.Value))
                {
                    var token = tokensByLine[location.Line].SingleOrDefault();
                    if (token is null || !WorkspaceIdentifierSpans.Supports(owner, "name", token.Text)) throw Unsupported(original, change.Path);
                    var spans = WorkspaceIdentifierSpans.Find(token.Text, change.Before!).ToArray();
                    if (spans.Length != 1) throw Unsupported(original, change.Path);
                    yield return (token.Span.ByteOffset + Encoding.UTF8.GetByteCount(token.Text.AsSpan(0, spans[0].Offset)), Encoding.UTF8.GetByteCount(change.Before!), Encoding.UTF8.GetBytes(change.After!));
                }
            }

            yield break;
        }

        if (change.Path.EndsWith("/right/path", StringComparison.Ordinal) && originals.GetValueOrDefault(ownerPath) is PathExpressionSyntax operand &&
            originals.Any(entry => entry.Value is QueryParameterSyntax { Matching: not null } && ownerPath.StartsWith(entry.Key + "/matching/", StringComparison.Ordinal)))
        {
            var token = tokensByLine[operand.Location.Line].SingleOrDefault() ?? throw Unsupported(original, change.Path);
            var spans = WorkspaceIdentifierSpans.FindMatchingArguments(token.Text, change.Before!).ToArray();
            if (spans.Length == 0) throw Unsupported(original, change.Path);
            foreach (var span in spans)
                yield return (token.Span.ByteOffset + Encoding.UTF8.GetByteCount(token.Text.AsSpan(0, span.Offset)), Encoding.UTF8.GetByteCount(change.Before!), Encoding.UTF8.GetBytes(change.After!));
            yield break;
        }

        if (change.Path.EndsWith("/left", StringComparison.Ordinal) && originals.GetValueOrDefault(ownerPath) is ComparisonConditionSyntax { Operator: ComparisonOperator.Contains, LeftExpression: null } comparison &&
            originals.Any(entry => entry.Value is QueryParameterSyntax { Matching: not null } && ownerPath.StartsWith(entry.Key + "/matching", StringComparison.Ordinal)))
        {
            var token = tokensByLine[comparison.Location.Line].SingleOrDefault() ?? throw Unsupported(original, change.Path);
            var spans = WorkspaceIdentifierSpans.Find(token.Text, change.Before!)
                .Where(span => token.Text.AsSpan(span.Offset + span.Length).TrimStart().StartsWith("contains ", StringComparison.Ordinal)).ToArray();
            if (spans.Length == 0) throw Unsupported(original, change.Path);
            foreach (var span in spans)
                yield return (token.Span.ByteOffset + Encoding.UTF8.GetByteCount(token.Text.AsSpan(0, span.Offset)), Encoding.UTF8.GetByteCount(change.Before!), Encoding.UTF8.GetBytes(change.After!));
            yield break;
        }

        yield return IdentifierPatch(original, originals, tokensByLine, change);
        if (change.Path.EndsWith("/target", StringComparison.Ordinal) && originals.GetValueOrDefault(ownerPath) is DependsOnSyntax dependency)
        {
            foreach (var location in dependency.DirectiveLocations.Where(pair => pair.Key.StartsWith(DirectiveLocationKeys.RepeatedDependencyPrefix, StringComparison.Ordinal)).Select(pair => pair.Value))
            {
                yield return IdentifierPatch(original, originals, tokensByLine, change, location);
            }
        }
    }

    static (int Offset, int Length, byte[] Bytes) IdentifierPatch(
        WorkspaceDocument original,
        Dictionary<string, SyntaxNode> originals,
        ILookup<int, WorkspaceSourceToken> tokensByLine,
        WorkspaceTriviaChange change,
        SourceLocation? occurrence = null)
    {
        var ownerPath = change.Path;
        SyntaxNode? owner = null;
        for (var separator = ownerPath.LastIndexOf('/'); separator >= 0; separator = ownerPath.LastIndexOf('/'))
        {
            ownerPath = ownerPath[..separator];
            if (originals.TryGetValue(ownerPath, out owner)) break;
        }

        if (owner is null) throw Unsupported(original, change.Path);
        var member = change.Path[(ownerPath.Length + 1)..];
        if (owner is ObjectMemberSyntax { RawLocation: { } keyStart, RawLength: { } keyLength } && member == "name")
        {
            var range = WorkspaceSourceRanges.Bytes([.. tokensByLine[keyStart.Line]], keyStart, keyLength) ?? throw Unsupported(original, change.Path);
            var authored = Encoding.UTF8.GetString(original.Bytes.AsSpan(range.Offset, range.Length));
            var name = authored.StartsWith('"') ? StringLiteral.Unescape(authored[1..^1]) : LineText.Unescape(authored);
            if (name != change.Before || change.After is null)
            {
                throw Unsupported(original, change.Path);
            }

            return (range.Offset, range.Length, Encoding.UTF8.GetBytes(ScreenplaySyntaxText.MemberName(change.After)));
        }

        var location = occurrence ?? owner.Location;
        if (owner is ReadModelSyntax or GraphSyntax && member == "sink" && !owner.DirectiveLocations.TryGetValue("sink", out location))
        {
            throw Unsupported(original, change.Path);
        }
        if (owner is ConstraintSyntax namedConstraint && member == "name")
        {
            // Additional rules repeat their declaration's name without another authored token.
            // Identical header patches coalesce, and the complete intended tree must still reparse.
            var declaration = namedConstraint;
            var additional = ownerPath.IndexOf("/additionalRules/", StringComparison.Ordinal);
            if (additional >= 0 && originals.GetValueOrDefault(ownerPath[..additional]) is ConstraintSyntax root && root.Name == change.Before)
            {
                declaration = root;
            }
            if (!declaration.DirectiveLocations.TryGetValue("header", out location)) throw Unsupported(original, change.Path);
        }
        if (owner is ConstraintSyntax constraint && member.StartsWith("releasedBy/", StringComparison.Ordinal))
        {
            var releases = constraint.ReleasedBy.ToArray();
            if (!int.TryParse(member["releasedBy/".Length..], out var position) || position < 0 || position >= releases.Length ||
                !constraint.DirectiveLocations.TryGetValue(DirectiveLocationKeys.ForValue("released by", releases, position), out location))
            {
                throw Unsupported(original, change.Path);
            }
        }

        if (owner is PersonaSyntax persona && member.StartsWith("audiences/", StringComparison.Ordinal))
        {
            var named = persona.Audiences.ToArray();
            if (!int.TryParse(member["audiences/".Length..], out var position) || position < 0 || position >= named.Length ||
                !persona.DirectiveLocations.TryGetValue(DirectiveLocationKeys.ForValue("audience", named, position), out location))
            {
                throw Unsupported(original, change.Path);
            }
        }

        var token = tokensByLine[location.Line].SingleOrDefault();
        if (token is null || !WorkspaceIdentifierSpans.Supports(owner, member, token.Text))
        {
            throw Unsupported(original, change.Path);
        }

        // Composite parts record distinct name and type columns even when both identifiers have the same text.
        // Do not extend that proof to unrelated nodes whose locations may only identify a containing header.
        var parentPath = ownerPath[..ownerPath.LastIndexOf('/')];
        var positioned = (owner is EventStreamIdPartSyntax && member == "name") ||
            (owner is TypeRefSyntax && member == "name" && originals.GetValueOrDefault(parentPath) is EventStreamIdPartSyntax);
        var spans = WorkspaceIdentifierSpans.Find(owner, member, token.Text, change.Before!, positioned ? location.Column - token.Span.Column : null)
            .Where(span => owner is not DependsOnSyntax || span.Offset > token.Text.IndexOf("on", StringComparison.Ordinal) + 1).ToArray();
        if (spans.Length != 1)
        {
            throw Unsupported(original, change.Path);
        }

        var offset = token.Span.ByteOffset + Encoding.UTF8.GetByteCount(token.Text.AsSpan(0, spans[0].Offset));
        return (offset, Encoding.UTF8.GetByteCount(change.Before!), Encoding.UTF8.GetBytes(change.After!));
    }

    static (int Offset, int Length, byte[] Bytes) SpanPatch(
        WorkspaceDocument original,
        ILookup<int, WorkspaceSourceToken> tokensByLine,
        WorkspaceTriviaChange change,
        SyntaxNode before,
        SyntaxNode? after,
        NumericMode mode)
    {
        if (change.Kind == WorkspaceTriviaChangeKind.ImplementationHint && before is ImplementationHintSyntax hint && after is ImplementationHintSyntax replacementHint)
        {
            var token = tokensByLine[hint.Location.Line].SingleOrDefault();
            var first = token?.Text.IndexOf('"') ?? -1;
            var last = token?.Text.LastIndexOf('"') ?? -1;
            if (token is null || first < 0 || last <= first || StringLiteral.Unescape(token.Text[(first + 1)..last]) != hint.Text)
            {
                throw Unsupported(original, change.Path);
            }

            return (token.Span.ByteOffset + Encoding.UTF8.GetByteCount(token.Text.AsSpan(0, first)),
                Encoding.UTF8.GetByteCount(token.Text.AsSpan(first, last - first + 1)), Encoding.UTF8.GetBytes(StringLiteral.Quote(replacementHint.Text)));
        }

        if (change.Kind == WorkspaceTriviaChangeKind.EventPin && before is EventSyntax declaration && after is EventSyntax changed)
        {
            return EventPinPatch(original, declaration, changed);
        }

        var (start, length, text) = (change.Kind, before, after) switch
        {
            (WorkspaceTriviaChangeKind.LiteralValue, LiteralExpressionSyntax literal, LiteralExpressionSyntax replacement) =>
                (literal.RawLocation!, literal.RawLength!.Value, ScreenplaySyntaxText.Expression(replacement, mode)),
            (WorkspaceTriviaChangeKind.MappingSource, PropertyMappingSyntax mapping, PropertyMappingSyntax replacement) =>
                (mapping.SourceLocation!, mapping.SourceLength!.Value, ScreenplaySyntaxText.Expression(replacement.Source, mode)),
            (WorkspaceTriviaChangeKind.Mapping, PropertyMappingSyntax mapping, PropertyMappingSyntax replacement) when mapping.SourceLocation!.Line == mapping.Location.Line =>
                (mapping.Location, mapping.SourceLocation.Column - mapping.Location.Column + mapping.SourceLength!.Value, $"{replacement.Property} = {ScreenplaySyntaxText.Expression(replacement.Source, mode)}"),
            _ => throw Unsupported(original, change.Path)
        };
        var range = WorkspaceSourceRanges.Bytes([.. tokensByLine[start.Line]], start, length) ?? throw Unsupported(original, change.Path);
        return (range.Offset, range.Length, Encoding.UTF8.GetBytes(text));
    }

    static (int Offset, int Length, byte[] Bytes) EventPinPatch(WorkspaceDocument original, EventSyntax before, EventSyntax after)
    {
        var tokens = WorkspaceSourceTokenizer.Tokenize(original).Tokens;
        if (before.Id is not null && after.Id is null && before.DirectiveLocations.TryGetValue("id", out var location))
        {
            var line = tokens.Where(value => value.Span.Line == location.Line).ToArray();
            if (line.Any(value => value.Kind == WorkspaceSourceTokenKind.Comment))
            {
                // Keep a trailing comment on its original line, exactly once.
                var token = line.Single(value => value.Kind == WorkspaceSourceTokenKind.Text);
                return (token.Span.ByteOffset, token.Span.ByteLength, []);
            }

            var start = line[0].Span.ByteOffset;
            var end = line[^1].Span;
            return (start, end.ByteOffset + end.ByteLength - start, []);
        }

        if (before.Id is not null || after.Id is null)
        {
            throw Unsupported(original, "event/id");
        }

        var header = tokens.Where(value => value.Span.Line == before.Location.Line).ToArray();
        var ending = header.LastOrDefault(value => value.Kind == WorkspaceSourceTokenKind.LineEnding);
        var indentation = header.FirstOrDefault(value => value.Kind == WorkspaceSourceTokenKind.Indentation)?.Text ?? string.Empty;
        var next = tokens.FirstOrDefault(value => value.Span.Line > before.Location.Line && value.Kind == WorkspaceSourceTokenKind.Text);
        var childIndentation = next is not null && next.Span.Column > indentation.Length + 1
            ? tokens.FirstOrDefault(value => value.Span.Line == next.Span.Line && value.Kind == WorkspaceSourceTokenKind.Indentation)?.Text ?? (indentation + "  ")
            : indentation + "  ";
        var newline = ending?.Text ?? "\n";
        var text = (ending is null ? newline : string.Empty) + childIndentation + "id " + StringLiteral.Quote(after.Id) + newline;
        return (ending is null ? original.Bytes.Length : ending.Span.ByteOffset + ending.Span.ByteLength, 0, Encoding.UTF8.GetBytes(text));
    }

    static InvalidWorkspaceAuthoring Unsupported(WorkspaceDocument document, string path) =>
        new($"No unique supported identifier, literal or mapping span for '{document.Path}:{path}'. Choose explicit CanonicalizeTouchedDocuments; no trivia was discarded.");
}
