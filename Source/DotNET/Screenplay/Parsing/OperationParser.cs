// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class OperationParser
{
    internal static (OperationSyntax Operation, List<PropertyMappingSyntax> Mappings) Parse(ParserContext context, SourceLine header, bool inline = false)
    {
        var match = (inline ? InlineHeaderRegex() : HeaderRegex()).Match(header.Content);
        if (!match.Success) context.Error(DiagnosticCodes.InvalidOperationDeclaration, "Expected an operation declaration with one name.", header.Location);
        var body = new OperationBody(context, match.Groups[1].Value, inline);
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            body.Read(line);
        }

        return body.Build(header.Location);
    }

    internal static void RejectChildren(ParserContext context, SourceLine line, string code, string message)
    {
        if (!context.TryPeekChild(line.Indent, out var child)) return;
        context.Error(code, message, child.Location);
        context.SkipBlock(line.Indent);
    }

    [GeneratedRegex(@"^operation\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^produces\s+operation\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex InlineHeaderRegex();

    [GeneratedRegex(@"^uses\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex UsesRegex();

    sealed class OperationBody(ParserContext context, string name, bool inline)
    {
        readonly OperationInputs _inputs = new(context, name, inline);
        readonly Dictionary<string, SourceLocation> _locations = [];
        string? _description;
        string? _uses;
        OperationPhaseSyntax? _execute;
        OperationPhaseSyntax? _compensate;

        public void Read(SourceLine line)
        {
            var reference = UsesRegex().Match(line.Content);
            if (_inputs.TryRead(line, reference.Success)) return;

            if (LineText.FirstWord(line.Content) == "description")
            {
                _description = DescriptionParser.Parse(context, line, _description, $"Operation '{name}'", out _);
                _locations.TryAdd("description", line.Location);
            }
            else if (reference.Success)
            {
                ReadSystemReference(line, reference);
            }
            else if (line.Content == "execute" || line.Content == "compensate")
            {
                ReadPhase(line);
            }
            else
            {
                context.Error(DiagnosticCodes.InvalidOperationDeclaration, $"Unexpected '{line.Content}' in operation - expected uses, an input, description, execute or compensate.", line.Location);
                context.SkipBlock(line.Indent);
            }
        }

        public (OperationSyntax Operation, List<PropertyMappingSyntax> Mappings) Build(SourceLocation location)
        {
            if (_uses is null) context.Error(DiagnosticCodes.InvalidSystemReference, "An operation requires exactly one 'uses <System>'.", location);
            return (new(name, _uses ?? string.Empty, _inputs.Properties, location)
            {
                Description = _description,
                Execute = _execute,
                Compensate = _compensate,
                DirectiveLocations = _locations
            }, _inputs.Mappings);
        }

        void ReadSystemReference(SourceLine line, Match reference)
        {
            if (_uses is not null) context.Error(DiagnosticCodes.InvalidSystemReference, "An operation declares exactly one 'uses <System>'.", line.Location);
            else _uses = reference.Groups[1].Value;
            _locations.TryAdd("uses", line.LocationAt(reference.Groups[1].Index));
            RejectChildren(context, line, DiagnosticCodes.InvalidSystemReference, "A system reference cannot have children.");
        }

        void ReadPhase(SourceLine line)
        {
            var phase = ParsePhase(context, line);
            ref var selected = ref (line.Content == "execute" ? ref _execute : ref _compensate);
            if (selected is not null)
            {
                context.Error(DiagnosticCodes.InvalidOperationDeclaration, $"An operation declares {line.Content} at most once.", line.Location);
                return;
            }

            selected = phase;
        }
    }
}
