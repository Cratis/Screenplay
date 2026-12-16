// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax.Specifications;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class SpecificationParser
{
    static void ParseGivenIdentity(ParserContext context, SourceLine line, GivenBodyState state)
    {
        if (state.Identity is not null)
        {
            context.Error(DiagnosticCodes.DuplicateSpecificationIdentity, "A specification has at most one 'given identity' block.", line.Location);
            SkipBody(context, line.Indent);
            return;
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var locations = new Dictionary<string, SourceLocation>(StringComparer.Ordinal);
        if (!IdentityHeaderRegex().IsMatch(line.Content))
        {
            context.Error(DiagnosticCodes.InvalidSpecificationIdentityLiteral, "Expected a bare 'given identity' header.", line.Location);
            SkipBody(context, line.Indent);
        }
        else if (!context.TryPeekChild(line.Indent, out _))
        {
            context.Error(DiagnosticCodes.EmptySpecificationIdentity, "A 'given identity' block requires at least one field.", line.Location);
        }
        else
        {
            while (context.TryPeekChild(line.Indent, out var child))
            {
                context.Reader.TakeSignificant();
                ParseIdentityMember(context, child, values, locations);
            }
        }

        state.Identity = new(values.GetValueOrDefault("subject"), values.GetValueOrDefault("name"), values.GetValueOrDefault("userName"), line.Location)
        {
            DirectiveLocations = locations
        };
    }

    static void ParseIdentityMember(ParserContext context, SourceLine child, Dictionary<string, string> values, Dictionary<string, SourceLocation> locations)
    {
        var field = IdentityFieldRegex().Match(child.Content).Value;
        if (field.Length == 0)
        {
            context.Error(DiagnosticCodes.UnknownSpecificationIdentityMember, "A 'given identity' block only accepts subject, name and userName.", child.Location);
        }
        else if (!locations.TryAdd(field, child.Location))
        {
            context.Error(DiagnosticCodes.DuplicateSpecificationIdentityMember, $"Audit identity field '{field}' is repeated.", child.Location);
        }
        else if (IdentityLiteralRegex().Match(child.Content[field.Length..]) is { Success: true } literal && !context.TryPeekChild(child.Indent, out _))
        {
            values.Add(field, StringLiteral.Unescape(literal.Groups[1].Value));
        }
        else
        {
            context.Error(DiagnosticCodes.InvalidSpecificationIdentityLiteral, $"Audit identity field '{field}' requires a string literal.", child.Location);
        }

        SkipBody(context, child.Indent);
    }

    [GeneratedRegex("^given\\s+identity$", RegexOptions.NonBacktracking)]
    private static partial Regex IdentityHeaderRegex();

    [GeneratedRegex("^given\\s+identity\\b", RegexOptions.NonBacktracking)]
    private static partial Regex IdentityPrefixRegex();

    [GeneratedRegex("^(subject|name|userName)\\b", RegexOptions.NonBacktracking)]
    private static partial Regex IdentityFieldRegex();

    [GeneratedRegex("^\\s+\"(" + StringLiteral.BodyPattern + ")\"$", RegexOptions.NonBacktracking)]
    private static partial Regex IdentityLiteralRegex();
}
