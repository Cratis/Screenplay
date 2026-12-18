// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceTriviaPrinter
{
    static bool IsPlacementName(WorkspaceTriviaChange change, SyntaxNode? owner) =>
        change.Path.EndsWith("/name", StringComparison.Ordinal) && owner is ModuleSyntax { IsPlacement: true } or FeatureSyntax { IsPlacement: true };

    static bool IsContainsOperand(WorkspaceTriviaChange change, SyntaxNode? owner) =>
        change.Path.EndsWith("/left", StringComparison.Ordinal) && owner is ComparisonConditionSyntax { Operator: ComparisonOperator.Contains, LeftExpression: null };

    static bool HasDirectivePrefix(KeyValuePair<string, SourceLocation> entry, string prefix) => entry.Key.StartsWith(prefix, StringComparison.Ordinal);

    static Patch Rename(WorkspaceSourceToken token, int offset, WorkspaceTriviaChange change)
    {
        var before = change.Before!;
        var after = change.After!;
        var edit = IdentifierEdit(token, offset, before.Length, change.Path, after);
        var segments = before.Split('.');
        var replacements = after.Split('.');
        if (segments.Length != replacements.Length || segments.Length == 1 || before == after) return edit;

        var sites = new List<WorkspaceLocatedIdentifier>();
        for (var segment = 0; segment < segments.Length; segment++)
        {
            var length = segments[segment].Length;
            if (segments[segment] != replacements[segment])
                sites.Add(new(change.Path, IdentifierSpan(token, offset, length)));
            offset += length + 1;
        }

        return edit with { Identifiers = [.. sites] };
    }

    static Patch IdentifierEdit(WorkspaceSourceToken token, int offset, int length, string path, string replacement)
    {
        var span = IdentifierSpan(token, offset, length);
        return new(span.ByteOffset, span.ByteLength, Encoding.UTF8.GetBytes(replacement), [new(path, span)]);
    }

    static WorkspaceSourceSpan IdentifierSpan(WorkspaceSourceToken token, int offset, int length) => token.Span with
        {
            TextOffset = token.Span.TextOffset + offset,
            TextLength = length,
            ByteOffset = token.Span.ByteOffset + Encoding.UTF8.GetByteCount(token.Text.AsSpan(0, offset)),
            ByteLength = Encoding.UTF8.GetByteCount(token.Text.AsSpan(offset, length)),
            Column = token.Span.Column + offset
        };

    static IEnumerable<(int Offset, int Length)> FindContainsOperands(WorkspaceSourceToken token, string name) =>
        WorkspaceIdentifierSpans.Find(token.Text, name)
            .Where(span => token.Text.AsSpan(span.Offset + span.Length).TrimStart().StartsWith("contains ", StringComparison.Ordinal));

    IEnumerable<Patch> IdentifierPatches(WorkspaceTriviaChange change)
    {
        var ownerPath = change.Path[..change.Path.LastIndexOf('/')];
        var owner = originals.GetValueOrDefault(ownerPath);
        if (IsPlacementName(change, owner)) return PlacementHeaderPatches(owner as ModuleSyntax, change);
        if (owner is PathExpressionSyntax operand && IsMatchingArgument(change, ownerPath))
        {
            return MatchingPatches(change, operand.Location, containsOperand: false);
        }
        if (IsContainsOperand(change, owner) && IsQueryMatching(ownerPath, "/matching"))
        {
            return MatchingPatches(change, owner!.Location, containsOperand: true);
        }

        return IdentifierAndDependencyPatches(change, owner);
    }

    bool IsMatchingArgument(WorkspaceTriviaChange change, string ownerPath) =>
        change.Path.EndsWith("/right/path", StringComparison.Ordinal) && IsQueryMatching(ownerPath, "/matching/");

    bool IsQueryMatching(string ownerPath, string suffix) =>
        originals.Any(entry => entry.Value is QueryParameterSyntax { Matching: not null } && ownerPath.StartsWith(entry.Key + suffix, StringComparison.Ordinal));

    IEnumerable<Patch> PlacementHeaderPatches(ModuleSyntax? module, WorkspaceTriviaChange change)
    {
        // Placement ancestors have no authored token. A placed module can also absorb one or more
        // explicit restatements of its header; patch those actual headers, never the synthetic location.
        if (module is null) yield break;
        var headers = module.DirectiveLocations.Where(pair => HasDirectivePrefix(pair, DirectiveLocationKeys.PlacementHeaderPrefix));
        foreach (var (_, location) in headers)
        {
            var token = SupportedToken(module, "name", location, change.Path);
            var spans = WorkspaceIdentifierSpans.Find(token.Text, change.Before!).ToArray();
            if (spans.Length != 1) throw Unsupported(change.Path);
            yield return Rename(token, spans[0].Offset, change);
        }
    }

    IEnumerable<Patch> MatchingPatches(WorkspaceTriviaChange change, SourceLocation location, bool containsOperand)
    {
        var token = tokensByLine[location.Line].SingleOrDefault() ?? throw Unsupported(change.Path);
        var spans = (containsOperand ? FindContainsOperands(token, change.Before!) : WorkspaceIdentifierSpans.FindMatchingArguments(token.Text, change.Before!)).ToArray();
        if (spans.Length == 0) throw Unsupported(change.Path);
        foreach (var span in spans)
        {
            yield return Rename(token, span.Offset, change);
        }
    }

    IEnumerable<Patch> IdentifierAndDependencyPatches(WorkspaceTriviaChange change, SyntaxNode? owner)
    {
        yield return IdentifierPatch(change);
        if (!change.Path.EndsWith("/target", StringComparison.Ordinal) || owner is not DependsOnSyntax dependency) yield break;
        var occurrences = dependency.DirectiveLocations.Where(pair => HasDirectivePrefix(pair, DirectiveLocationKeys.RepeatedDependencyPrefix));
        foreach (var (_, location) in occurrences)
        {
            yield return IdentifierPatch(change, location);
        }
    }

    Patch IdentifierPatch(WorkspaceTriviaChange change, SourceLocation? occurrence = null)
    {
        var owner = IdentifierOwner(change);
        if (owner.Member == "name" && owner.Node is ObjectMemberSyntax { RawLocation: { } keyStart, RawLength: { } keyLength })
        {
            return ObjectMemberPatch(change, keyStart, keyLength);
        }

        var location = IdentifierLocation(change, owner, occurrence);
        var token = SupportedToken(owner.Node, owner.Member, location, change.Path);
        var column = HasPreciseIdentifier(owner) ? location.Column - token.Span.Column : (int?)null;
        var spans = WorkspaceIdentifierSpans.Find(owner.Node, owner.Member, token.Text, change.Before!, column)
            .Where(span => owner.Node is not DependsOnSyntax || span.Offset > token.Text.IndexOf("on", StringComparison.Ordinal) + 1).ToArray();
        if (spans.Length != 1) throw Unsupported(change.Path);

        return Rename(token, spans[0].Offset, change);
    }

    IdentifierSite IdentifierOwner(WorkspaceTriviaChange change)
    {
        var ownerPath = change.Path;
        for (var separator = ownerPath.LastIndexOf('/'); separator >= 0; separator = ownerPath.LastIndexOf('/'))
        {
            ownerPath = ownerPath[..separator];
            if (originals.TryGetValue(ownerPath, out var owner)) return new(ownerPath, owner, change.Path[(ownerPath.Length + 1)..]);
        }

        throw Unsupported(change.Path);
    }

    Patch ObjectMemberPatch(WorkspaceTriviaChange change, SourceLocation start, int length)
    {
        var range = WorkspaceSourceRanges.Bytes([.. tokensByLine[start.Line]], start, length) ?? throw Unsupported(change.Path);
        var authored = Encoding.UTF8.GetString(original.Bytes.AsSpan(range.Offset, range.Length));
        var name = authored.StartsWith('"') ? StringLiteral.Unescape(authored[1..^1]) : LineText.Unescape(authored);
        if (name != change.Before || change.After is null) throw Unsupported(change.Path);

        var token = tokensByLine[start.Line].Single();
        return IdentifierEdit(token, start.Column - token.Span.Column, length, change.Path, ScreenplaySyntaxText.MemberName(change.After));
    }

    SourceLocation IdentifierLocation(WorkspaceTriviaChange change, IdentifierSite site, SourceLocation? occurrence) => site.Node switch
    {
        ReadModelSyntax or GraphSyntax when site.Member == "sink" => DirectiveLocation(site.Node, "sink", change.Path),
        ConstraintSyntax constraint => ConstraintLocation(constraint, site, change, occurrence),
        PersonaSyntax persona when site.Member.StartsWith("audiences/", StringComparison.Ordinal) =>
            DirectiveLocation(persona, IndexedDirective("audience", persona.Audiences.ToArray(), site.Member["audiences/".Length..], change.Path), change.Path),
        _ => occurrence ?? site.Node.Location
    };

    SourceLocation ConstraintLocation(ConstraintSyntax constraint, IdentifierSite site, WorkspaceTriviaChange change, SourceLocation? occurrence)
    {
        if (site.Member == "name")
        {
            return DirectiveLocation(ConstraintDeclaration(constraint, site, change), "header", change.Path);
        }
        if (site.Member.StartsWith("releasedBy/", StringComparison.Ordinal))
        {
            var key = IndexedDirective("released by", constraint.ReleasedBy.ToArray(), site.Member["releasedBy/".Length..], change.Path);
            return DirectiveLocation(constraint, key, change.Path);
        }

        return occurrence ?? constraint.Location;
    }

    ConstraintSyntax ConstraintDeclaration(ConstraintSyntax constraint, IdentifierSite site, WorkspaceTriviaChange change)
    {
        // Additional rules repeat their declaration's name without another authored token.
        // Identical header patches coalesce, and the complete intended tree must still reparse.
        var additional = site.Path.IndexOf("/additionalRules/", StringComparison.Ordinal);
        if (additional < 0) return constraint;
        return originals.GetValueOrDefault(site.Path[..additional]) is ConstraintSyntax root && root.Name == change.Before ? root : constraint;
    }

    string IndexedDirective(string directive, string[] values, string index, string path)
    {
        if (!int.TryParse(index, out var position) || (uint)position >= (uint)values.Length) throw Unsupported(path);
        return DirectiveLocationKeys.ForValue(directive, values, position);
    }

    SourceLocation DirectiveLocation(SyntaxNode owner, string key, string path) =>
        owner.DirectiveLocations.TryGetValue(key, out var location) ? location : throw Unsupported(path);

    WorkspaceSourceToken SupportedToken(SyntaxNode owner, string member, SourceLocation location, string path)
    {
        var token = tokensByLine[location.Line].SingleOrDefault();
        if (token is null || !WorkspaceIdentifierSpans.Supports(owner, member, token.Text)) throw Unsupported(path);
        return token;
    }

    bool HasPreciseIdentifier(IdentifierSite site)
    {
        // Composite parts record distinct name and type columns even when both identifiers have the same text.
        // Do not extend that proof to unrelated nodes whose locations may only identify a containing header.
        var parentPath = site.Path[..site.Path.LastIndexOf('/')];
        if (site.Member == "property" && site.Node is PropertyMappingSyntax) return true;
        if (site.Member != "name") return false;
        return site.Node is EventStreamIdPartSyntax || (site.Node is TypeRefSyntax && originals.GetValueOrDefault(parentPath) is EventStreamIdPartSyntax);
    }

    readonly record struct IdentifierSite(string Path, SyntaxNode Node, string Member);
}
