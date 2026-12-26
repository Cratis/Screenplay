// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>authorize</c> declarations - the policies a caller has to satisfy, and how they combine.
/// </summary>
internal static partial class AuthorizeParser
{
    // Each owner's import list retains its identity through syntax copies without adding public metadata.
    static readonly ConditionalWeakTable<IEnumerable<FileImportSyntax>, object> _refusedOwners = [];

    static readonly LogicalConditionDiagnostics _diagnostics = new(
        DiagnosticCodes.UnexpectedTokenInAuthorize,
        DiagnosticCodes.UnclosedAuthorizeGroup,
        "authorize");

    /// <summary>
    /// Parses an <c>authorize</c> declaration from its already consumed first line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The consumed <see cref="SourceLine"/> holding the <c>authorize</c> keyword.</param>
    /// <returns>The parsed <see cref="AuthorizeSyntax"/>, or <c>null</c> when it requires nothing.</returns>
    public static AuthorizeSyntax? Parse(ParserContext context, SourceLine line)
    {
        var text = line.Content["authorize".Length..];
        while (context.TryPeekChild(line.Indent, out var child) && ContinuationRegex().IsMatch(child.Content))
        {
            context.Reader.TakeSignificant();
            text += " " + child.Content;
        }

        var tokens = Tokenize(text, out var implicitConjunction);
        if (tokens.Count == 0)
        {
            context.Error(DiagnosticCodes.AuthorizeWithoutPolicy, "Expected at least one policy after 'authorize'", line.Location);
            return null;
        }

        if (implicitConjunction)
        {
            context.Add(new(
                DiagnosticSeverity.Information,
                DiagnosticCodes.ImplicitAuthorizationConjunction,
                "Write 'and' between adjacent policies in 'authorize'.",
                line.Location));
        }

        var requirement = LogicalConditionParser.Parse(
            context,
            tokens,
            line.Location,
            ParseReference,
            static (left, @operator, right, location) => new LogicalPolicyRequirementSyntax(left, @operator, right, location),
            _diagnostics);

        if (requirement is null) return null;
        var mappings = new List<PolicyInputMappingSyntax>();
        while (context.TryPeekChild(line.Indent, out var child) && MappingRegex().Match(child.Content) is { Success: true } mapping)
        {
            context.Reader.TakeSignificant();
            mappings.Add(new(mapping.Groups[1].Value, mapping.Groups[2].Value, child.Location));
        }

        if (mappings.Count > 0 && requirement is not PolicyReferenceSyntax)
        {
            context.Error(DiagnosticCodes.InvalidPolicyReference, "An input mapping block belongs to a single policy; write one 'authorize' line per policy to map its inputs.", mappings[0].Location);
        }

        return new AuthorizeSyntax(requirement, line.Location) { Mappings = mappings.Count == 0 ? null : mappings };
    }

    internal static void RecordOwnerRefusal(IEnumerable<FileImportSyntax> imports) => _refusedOwners.GetOrCreateValue(imports);

    internal static bool OwnerWasRefused(IEnumerable<FileImportSyntax> imports) => _refusedOwners.TryGetValue(imports, out _);

    internal static AuthorizeSyntax? Combine(AuthorizeSyntax? first, AuthorizeSyntax? next, ParserContext context)
    {
        if (first is null) return next;
        if (next is null) return first;
        var depth = 1 + Math.Max(RequirementDepth(first.Requirement), RequirementDepth(next.Requirement));
        if (!new ConditionDepthBudget(context, next.Location).AllowsDepth(depth)) return null;

        var combined = (first.Mappings ?? []).Concat(next.Mappings ?? []).ToList();
        var requirement = new LogicalPolicyRequirementSyntax(OwnMappings(first), LogicalOperator.And, OwnMappings(next), first.Location);
        return new AuthorizeSyntax(requirement, first.Location) { Mappings = combined.Count == 0 ? null : combined };
    }

    static PolicyRequirementSyntax OwnMappings(AuthorizeSyntax gate) =>
        gate.Requirement is PolicyReferenceSyntax { Mappings: null } reference && gate.Mappings is { } mappings && mappings.Any()
            ? reference with { Mappings = mappings }
            : gate.Requirement;

    /// <summary>
    /// Finds where an implicit conjunction sits between adjacent operands in one line of an authorize.
    /// </summary>
    /// <param name="text">The comment-free text of the line, after the <c>authorize</c> keyword on the first line.</param>
    /// <param name="previous">The last token of the preceding text, updated to the last token of this text.</param>
    /// <returns>The offsets in <paramref name="text"/> of each operand that needs an <c>and</c> before it.</returns>
    internal static List<int> ImplicitConjunctionOffsets(string text, ref string? previous)
    {
        var offsets = new List<int>();
        foreach (Match match in TokenRegex().Matches(text))
        {
            if (previous is not null && IsOperandEnd(previous) && IsOperandStart(match.Value))
            {
                offsets.Add(match.Index);
            }

            previous = match.Value;
        }

        return offsets;
    }

    /// <summary>
    /// Gets whether a line continues an <c>authorize</c> declaration.
    /// </summary>
    /// <param name="content">The comment-free content of the following line.</param>
    /// <returns>True when the line is a continuation.</returns>
    internal static bool IsContinuation(string content) => ContinuationRegex().IsMatch(content);

    static int RequirementDepth(PolicyRequirementSyntax requirement)
    {
        var pending = new Stack<(PolicyRequirementSyntax Requirement, int Depth)>();
        pending.Push((requirement, 1));
        var maximum = 1;
        while (pending.TryPop(out var current))
        {
            maximum = Math.Max(maximum, current.Depth);
            if (current.Requirement is LogicalPolicyRequirementSyntax logical)
            {
                pending.Push((logical.Left, current.Depth + 1));
                pending.Push((logical.Right, current.Depth + 1));
            }
        }

        return maximum;
    }

    static PolicyRequirementSyntax? ParseReference(ParserContext context, IReadOnlyList<string> tokens, ref int position, SourceLocation location)
    {
        if (position >= tokens.Count)
        {
            context.Error(DiagnosticCodes.AuthorizeWithoutPolicy, "Expected a policy name", location);
            return null;
        }

        var token = tokens[position++];
        if (!NameRegex().IsMatch(token))
        {
            context.Error(DiagnosticCodes.InvalidPolicyReference, $"Invalid policy reference '{token}' - policy names are PascalCase identifiers", location);
            return null;
        }

        return new PolicyReferenceSyntax(token, location);
    }

    /// <summary>
    /// Splits the text of an authorize into tokens, making the conjunction between adjacent policies explicit.
    /// </summary>
    /// <param name="text">The text to tokenize.</param>
    /// <param name="implicitConjunction">Whether an <c>and</c> was synthesized between adjacent operands.</param>
    /// <returns>The tokens, with a synthesized <c>and</c> wherever two operands sit side by side.</returns>
    /// <remarks>
    /// <c>authorize A B</c> has always meant both, by writing them next to each other. Turning that into the
    /// <c>and</c> it already means lets the one condition grammar parse this too, so <c>A or B and C</c>
    /// groups here exactly as it groups in a policy - which is the whole point: two policies next to each
    /// other and two policies joined by <c>or</c> used to produce a flat list that could not say which.
    /// </remarks>
    static List<string> Tokenize(string text, out bool implicitConjunction)
    {
        implicitConjunction = false;
        var tokens = new List<string>();
        foreach (var token in TokenRegex().Matches(text).Select(_ => _.Value))
        {
            if (tokens.Count > 0 && IsOperandEnd(tokens[^1]) && IsOperandStart(token))
            {
                tokens.Add("and");
                implicitConjunction = true;
            }

            tokens.Add(token);
        }

        return tokens;
    }

    static bool IsOperandEnd(string token) => token == ")" || IsName(token);

    static bool IsOperandStart(string token) => token == "(" || IsName(token);

    static bool IsName(string token) => token is not ("(" or ")" or "and" or "or");

    [GeneratedRegex(@"^([a-z]\w*)\s*=\s*([a-z]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex MappingRegex();

    [GeneratedRegex(@"^(?:(?:or|and)\s+)?[A-Za-z_(][\w\s()]*$", RegexOptions.NonBacktracking)]
    private static partial Regex ContinuationRegex();

    [GeneratedRegex(@"\(|\)|[A-Za-z_]\w*", RegexOptions.NonBacktracking)]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"^[A-Z]\w*$", RegexOptions.NonBacktracking)]
    private static partial Regex NameRegex();
}
