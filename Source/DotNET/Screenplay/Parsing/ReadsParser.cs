// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses the <c>reads</c> declaration naming a view a command or reaction trigger consults before it decides.
/// </summary>
internal static partial class ReadsParser
{
    /// <summary>
    /// Parses a <c>reads</c> declaration from its line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="line">The <see cref="SourceLine"/> holding the declaration.</param>
    /// <param name="canRefuse">Whether the read belongs to a command, the only place a missing instance is refused with a message.</param>
    /// <returns>The parsed <see cref="ReadsSyntax"/>, or <c>null</c> when the line is malformed.</returns>
    public static ReadsSyntax? Parse(ParserContext context, SourceLine line, bool canRefuse = false)
    {
        if (OptionalReadsRegex().IsMatch(line.Content))
        {
            RejectChildren(context, line);
            context.Error(DiagnosticCodes.OptionalReadsNotSupported, "Optional reads are not yet supported (see #308).", line.Location);
            return null;
        }

        var match = ReadsRegex().Match(line.Content);
        if (!match.Success)
        {
            RejectChildren(context, line);
            context.Error(
                DiagnosticCodes.InvalidReadsDeclaration,
                $"Invalid reads declaration '{line.Content}' - {Expected(line.Content)}",
                line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var alias = match.Groups[2];
        if (alias.Success && IsReservedAlias(alias.Value))
        {
            RejectChildren(context, line);
            context.Error(
                DiagnosticCodes.InvalidReadsDeclaration,
                $"Invalid reads declaration '{line.Content}' - '{alias.Value}' cannot be used as a reads alias",
                line.Location);
            return null;
        }

        var by = match.Groups[3];
        var message = ParseMessage(context, line, match.Groups[4], canRefuse);
        var parts = new List<PropertyMappingSyntax>();
        var hasBlock = false;
        CommandStreamSyntax? stream = null;
        string? allStreams = null;
        var hasStream = false;
        var directiveLocations = new Dictionary<string, SourceLocation>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(child.Content) == "stream" && canRefuse)
            {
                if (hasStream)
                {
                    context.Error(DiagnosticCodes.InvalidCommandStream, "A read can declare at most one stream route.", child.Location);
                    context.SkipBlock(child.Indent);
                    continue;
                }
                hasStream = true;
                var source = AllStreamsRegex().Match(child.Content);
                if (source.Success)
                {
                    allStreams = source.Groups[1].Value;
                    directiveLocations["stream"] = child.Location;
                    if (context.TryPeekChild(child.Indent, out var mapping))
                    {
                        context.Error(DiagnosticCodes.ReadsWithChildren, "A source-only read stream does not accept a stream id mapping.", mapping.Location);
                        context.SkipBlock(child.Indent);
                    }
                }
                else
                {
                    stream = ProducesParser.ParseQualifiedRoute(context, child);
                }
                continue;
            }
            if (child.Content != "by" || hasBlock || by.Success)
            {
                context.Error(DiagnosticCodes.ReadsWithChildren, "A reads line allows only one by child block, without a single by value.", child.Location);
                context.SkipBlock(child.Indent);
                continue;
            }
            hasBlock = true;
            directiveLocations["by"] = child.Location;
            while (context.TryPeekChild(child.Indent, out var part))
            {
                context.Reader.TakeSignificant();
                var mapping = PartRegex().Match(part.Content);
                if (!mapping.Success)
                {
                    context.Error(DiagnosticCodes.InvalidReadModelKeyLookup, "A reads by part must be '<part> = <source>'.", part.Location);
                    context.SkipBlock(part.Indent);
                    continue;
                }
                parts.Add(ExpressionParser.ParseMapping(context, mapping.Groups[1].Value, mapping.Groups[2], part));
            }
        }
        if (hasBlock && (parts.Count < 2 || parts.Select(part => part.Property).Distinct(StringComparer.Ordinal).Count() != parts.Count))
        {
            context.Error(DiagnosticCodes.InvalidReadModelKeyLookup, "A reads by block requires at least two distinct named key parts.", line.Location);
        }
        return new(match.Groups[1].Value, by.Success ? by.Value : null, line.Location)
        {
            Alias = alias.Success ? alias.Value : null,
            ByParts = parts,
            Stream = stream,
            AllStreams = allStreams,
            Message = message,
            DirectiveLocations = directiveLocations
        };
    }

    internal static void RejectChildren(ParserContext context, SourceLine line)
    {
        if (context.TryPeekChild(line.Indent, out var child))
        {
            context.Error(DiagnosticCodes.ReadsWithChildren, "A reads line allows only one by child block, without a single by value.", child.Location);
            context.SkipBlock(line.Indent);
        }
    }

    static bool IsReservedAlias(string alias) =>
        string.Equals(alias, "as", StringComparison.Ordinal) ||
        string.Equals(alias, "by", StringComparison.Ordinal) ||
        string.Equals(alias, "reads", StringComparison.Ordinal);

    static string Expected(string content)
    {
        var match = CapitalizedAliasRegex().Match(content);
        if (!match.Success) return "expected 'reads <ReadModel> [as <alias>] [by <value>]'";

        var written = match.Groups[1].Value;
        var alias = char.ToLowerInvariant(written[0]) + written[1..];
        return $"the alias '{written}' must start with a lowercase letter{(IsReservedAlias(alias) ? string.Empty : $"; write '{alias}'")}";
    }

    static string? ParseMessage(ParserContext context, SourceLine line, Group clause, bool canRefuse)
    {
        if (!clause.Success) return null;
        var written = clause.Value["message".Length..].Trim();
        var text = MessageRegex().Match(written);
        if (!text.Success || (text.Groups[1].Success && text.Groups[1].Value.Length == 0))
        {
            context.Error(
                DiagnosticCodes.InvalidReadsMessage,
                $"Invalid reads message '{written}' - expected 'message \"<text>\"' or 'message $strings.<key>'",
                line.Location);
            return null;
        }

        if (!canRefuse)
        {
            context.Error(
                DiagnosticCodes.ReadsMessageWithoutRefusal,
                "The message on a reads line is never shown: only a command read refuses a missing instance.",
                line.Location);
        }

        return text.Groups[1].Success ? StringLiteral.Unescape(text.Groups[1].Value) : text.Groups[2].Value;
    }

    [GeneratedRegex(@"^([a-z_]\w*)\s*=\s*(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex PartRegex();

    [GeneratedRegex(@"^reads\s+([A-Z]\w*)(?:\s+as\s+([a-z_]\w*))?(?:\s+by\s+([a-z_]\w*))?(?:\s+(message(?:\s.*)?))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ReadsRegex();

    [GeneratedRegex(@"^reads\s+[A-Z]\w*\s+as\s+([A-Z]\w*)(?:\s+by\s+[a-z_]\w*)?(?:\s+message(?:\s.*)?)?$", RegexOptions.NonBacktracking)]
    private static partial Regex CapitalizedAliasRegex();

    [GeneratedRegex("^(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\S+))$", RegexOptions.NonBacktracking)]
    private static partial Regex MessageRegex();

    [GeneratedRegex(@"^stream\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex AllStreamsRegex();

    [GeneratedRegex(@"^reads\s+[A-Z]\w*\s+optional(?:\s|$)", RegexOptions.NonBacktracking)]
    private static partial Regex OptionalReadsRegex();
}
