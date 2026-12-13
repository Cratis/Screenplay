// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class ReactionParser
{
    static InvocationRefusalSyntax? ParseRefusal(ParserContext context, SourceLine line)
    {
        var match = RefusalRegex().Match(line.Content);
        if (!match.Success || HasUnexpectedRefusalName(match))
        {
            context.Error(DiagnosticCodes.InvalidRefusalBranch, "Expected 'on refused [by validation | by constraint [<Name>] | by authorization]'.", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var kind = match.Groups[1].Success ? match.Groups[1].Value : "any";
        var name = match.Groups[2].Success ? match.Groups[2].Value : null;
        return new RefusalBody(context).Parse(line, kind, name);
    }

    static bool HasUnexpectedRefusalName(Match match) => match.Groups[2].Success && match.Groups[1].Value != "constraint";

    [GeneratedRegex(@"^on\s+refused(?:\s+by\s+(validation|constraint|authorization)(?:\s+([A-Za-z_]\w*(?:\.\w+)*))?)?$", RegexOptions.NonBacktracking)]
    private static partial Regex RefusalRegex();

    sealed class RefusalBody(ParserContext context)
    {
        readonly List<ProducesSyntax> _produces = [];
        readonly Dictionary<string, SourceLocation> _locations = [];
        bool _acknowledge;
        bool _reported;

        bool HasOutcome => _acknowledge || _produces.Count > 0;

        public InvocationRefusalSyntax Parse(SourceLine line, string kind, string? name)
        {
            while (context.TryPeekChild(line.Indent, out var child))
            {
                context.Reader.TakeSignificant();
                ParseChild(child);
            }

            if (!HasOutcome && !_reported)
            {
                context.Error(DiagnosticCodes.InvalidRefusalBranchBody, "A refusal branch must acknowledge or produce an event.", line.Location);
            }

            return new(kind, name, _acknowledge, _produces, line.Location) { DirectiveLocations = _locations };
        }

        void ParseChild(SourceLine child)
        {
            if (ReactionIdentityParser.IsDeclarationLine(child))
            {
                ReactionIdentityParser.Misplaced(context, child);
                _reported = true;
                return;
            }

            if (child.Content == "acknowledge")
            {
                ParseAcknowledge(child);
                return;
            }

            if (LineText.FirstWord(child.Content) == "produces")
            {
                ParseProduction(child);
                return;
            }

            ReportInvalidChild(child, "Expected 'acknowledge' or 'produces <Event>' in a refusal branch.");
            context.SkipBlock(child.Indent);
        }

        void ParseAcknowledge(SourceLine child)
        {
            if (HasOutcome || context.TryPeekChild(child.Indent, out _))
            {
                ReportInvalidChild(child, "A refusal branch contains 'acknowledge' alone or one or more 'produces' blocks.");
            }

            _acknowledge = true;
            _locations.TryAdd("acknowledge", child.Location);
            context.SkipBlock(child.Indent);
        }

        void ParseProduction(SourceLine child)
        {
            if (_acknowledge)
            {
                ReportInvalidChild(child, "A refusal branch cannot combine 'acknowledge' and 'produces'.");
            }

            if (ProducesParser.Parse(context, child) is { } produced)
            {
                _produces.Add(produced);
            }
            else
            {
                _reported = true;
            }
        }

        void ReportInvalidChild(SourceLine child, string message)
        {
            context.Error(DiagnosticCodes.InvalidRefusalBranchBody, message, child.Location);
            _reported = true;
        }
    }
}
