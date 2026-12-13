// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class OperationParser
{
    static readonly HashSet<string> _eventMetadata = new(StringComparer.Ordinal)
    {
        "for", "tag", "generation", "origin", "documentation", "namespace", "sequence", "correlation", "causation", "causedBy", "occurred"
    };

    [GeneratedRegex(@"^(.+?)\s*=(?:\s+(?<2>.+)|(?<2>[^=>\n].*))$", RegexOptions.NonBacktracking)]
    private static partial Regex TypedMappingRegex();

    sealed class OperationInputs(ParserContext context, string name, bool inline)
    {
        readonly HashSet<string> _names = new(StringComparer.Ordinal);

        public List<PropertySyntax> Properties { get; } = [];

        public List<PropertyMappingSyntax> Mappings { get; } = [];

        public bool TryRead(SourceLine line, bool isSystemReference)
        {
            var typed = TypedMappingRegex().Match(line.Content);
            var structured = FindStructuredMapping(line, typed);
            if (IsEventMetadata(typed, line))
            {
                context.Error(DiagnosticCodes.InvalidOperationDeclaration, "Operations cannot declare event routing or metadata; escape a keyword-named input with @.", line.Location);
                context.SkipBlock(line.Indent);
                return true;
            }

            // 'uses System' is intentionally a directive; @uses escapes an input of that name.
            var propertyLine = InputLine(line, typed, structured?.Marker);
            if (isSystemReference || PropertyLineParser.TryParse(propertyLine) is null) return false;

            var property = PropertyLineParser.Parse(context, propertyLine)!;
            if (RequiresMapping(typed, structured))
            {
                context.Error(DiagnosticCodes.InvalidOperationMapping, "An inline operation input requires '<property> <Type> = <source>'.", line.Location);
            }
            AddProperty(property, line);
            ReadMapping(property.Name, line, typed, structured);
            RejectChildren(context, line, DiagnosticCodes.InvalidOperationDeclaration, "An operation input cannot have children.");
            return true;
        }

        static bool IsEventMetadata(Match typed, SourceLine line) =>
            !typed.Success && _eventMetadata.Contains(LineText.FirstWord(line.Content));

        StructuredMapping? FindStructuredMapping(SourceLine line, Match typed)
        {
            if (!inline || typed.Success) return null;
            var marker = StructuredBlockParser.TrailingMarker(line.Content);
            return marker is not null || context.TryPeekChild(line.Indent, out _) ? new(marker) : null;
        }

        bool RequiresMapping(Match typed, StructuredMapping? structured) => inline && !typed.Success && structured is null;

        SourceLine InputLine(SourceLine line, Match typed, string? marker)
        {
            if (inline && typed.Success) return line with { Content = typed.Groups[1].Value.TrimEnd() };
            return marker is null ? line : line with { Content = line.Content[..^(marker.Length + 1)] };
        }

        void AddProperty(PropertySyntax property, SourceLine line)
        {
            if (property.IsSubject)
            {
                context.Error(DiagnosticCodes.InvalidSubjectOwner, "The subject modifier is only valid on event properties, not operation inputs (decision 0008: one data subject per event).", line.Location);
            }
            if (property.IsIdentifier || property.IsGenerated)
            {
                context.Error(DiagnosticCodes.InvalidOperationDeclaration, "Operation inputs cannot be identifier or generated properties.", line.Location);
            }
            if (!_names.Add(property.Name)) context.Error(DiagnosticCodes.DuplicateDeclaration, $"Operation '{name}' already declares input '{property.Name}'.", line.Location);
            Properties.Add(property);
        }

        void ReadMapping(string property, SourceLine line, Match typed, StructuredMapping? structured)
        {
            if (!inline) return;
            if (typed.Success) Mappings.Add(ExpressionParser.ParseMapping(context, property, typed.Groups[2], line));
            else if (structured is { } block) Mappings.Add(new(property, StructuredBlockParser.ParseValue(context, line, block.Marker), line.Location));
        }

        readonly record struct StructuredMapping(string? Marker);
    }
}
