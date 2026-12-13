// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class ReactionParser
{
    /// <summary>
    /// Parses an <c>invokes</c> declaration and the mappings that fill the command.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The consumed <see cref="SourceLine"/> holding the <c>invokes</c> keyword.</param>
    /// <param name="allowBranches"></param>
    /// <returns>The parsed <see cref="InvokesSyntax"/>, or <c>null</c> when the declaration is malformed.</returns>
    public static InvokesSyntax? ParseInvokes(ParserContext context, SourceLine line, bool allowBranches = true)
    {
        var match = InvokesRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidInvokesDeclaration, $"Invalid invokes declaration '{line.Content}' - expected 'invokes <Command>' or 'invokes <System>.<Ability>'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        return new InvocationBody(context, allowBranches).Parse(line, match.Groups[1].Value);
    }

    static PropertyMappingSyntax? ParseInvocationMapping(ParserContext context, SourceLine child)
    {
        var mapping = MappingRegex().Match(child.Content);
        if (mapping.Success)
        {
            return ExpressionParser.ParseMapping(context, LineText.Unescape(mapping.Groups[1].Value), mapping.Groups[2], child);
        }

        if (StructuredBlockParser.TryParseMapping(context, child, out var structured))
        {
            return structured;
        }

        context.Error(DiagnosticCodes.InvalidPropertyMapping, $"Invalid property mapping '{child.Content}' - expected '<property> = <source>'", child.Location, DiagnosticArguments.Empty.With("text", DiagnosticArgument.Text(child.Content)));
        return null;
    }

    static InvocationBranchSyntax? ParseBranch(ParserContext context, SourceLine line, string selector)
    {
        var produces = new List<ProducesSyntax>();
        var reported = false;
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(child.Content) == "produces")
            {
                if (ProducesParser.Parse(context, child) is { } produced) produces.Add(produced);
                else reported = true;
            }
            else
            {
                context.Error(DiagnosticCodes.InvalidRefusalBranchBody, $"Expected 'produces <Event>' in the 'on {selector}' branch.", child.Location);
                context.SkipBlock(child.Indent);
                reported = true;
            }
        }

        if (produces.Count == 0 && !reported)
        {
            context.Error(DiagnosticCodes.InvalidRefusalBranchBody, $"The 'on {selector}' branch must produce an event.", line.Location);
        }

        return new(selector, produces, line.Location);
    }

    [GeneratedRegex(@"^on\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex BranchRegex();

    [GeneratedRegex(@"^invokes\s+([A-Z]\w*(?:\.[A-Z]\w*)?)$", RegexOptions.NonBacktracking)]
    private static partial Regex InvokesRegex();

    [GeneratedRegex(@"^(@?[\w.]+)\s*=(?:\s+(?<2>.+)|(?<2>[^=>\n].*))$", RegexOptions.NonBacktracking)]
    private static partial Regex MappingRegex();

    sealed class InvocationBody(ParserContext context, bool allowBranches)
    {
        readonly List<PropertyMappingSyntax> _mappings = [];
        readonly List<InvocationRefusalSyntax> _refusals = [];
        readonly List<InvocationBranchSyntax> _branches = [];

        public InvokesSyntax Parse(SourceLine line, string target)
        {
            while (context.TryPeekChild(line.Indent, out var child))
            {
                context.Reader.TakeSignificant();
                ParseChild(child);
            }

            return new(target, _mappings, line.Location) { OnRefused = _refusals, Branches = _branches };
        }

        void ParseChild(SourceLine child)
        {
            if (ReactionIdentityParser.IsDeclarationLine(child))
            {
                ReactionIdentityParser.Misplaced(context, child);
                return;
            }

            if (BranchRegex().Match(child.Content) is { Success: true } branchMatch && !branchMatch.Groups[1].Value.StartsWith("refus", StringComparison.Ordinal))
            {
                ParseResultBranch(child, branchMatch.Groups[1].Value);
                return;
            }

            if (RefusalPrefixRegex().IsMatch(child.Content))
            {
                AddParsed(_refusals, ParseRefusal(context, child));
                return;
            }

            AddParsed(_mappings, ParseInvocationMapping(context, child));
        }

        void ParseResultBranch(SourceLine child, string selector)
        {
            if (!allowBranches)
            {
                context.Error(DiagnosticCodes.InvocationBranchesNotAllowed, $"'{child.Content}' is not allowed here - this invocation takes no result branches.", child.Location);
                context.SkipBlock(child.Indent);
                return;
            }

            AddParsed(_branches, ParseBranch(context, child, selector));
        }
    }
}
