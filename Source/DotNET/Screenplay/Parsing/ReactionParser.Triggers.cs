// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class ReactionParser
{
    static void AddParsed<T>(List<T> list, T? value)
        where T : class
    {
        if (value is not null)
        {
            list.Add(value);
        }
    }

    sealed class TriggerBody(ParserContext context)
    {
        readonly List<TriggerDataSyntax> _data = [];
        readonly List<ReadsSyntax> _reads = [];
        readonly List<ProducesSyntax> _produces = [];
        readonly List<InvokesSyntax> _invokes = [];
        readonly Dictionary<string, SourceLocation> _directiveLocations = [];
        FileReferenceSyntax? _file;
        CodeBlockSyntax? _code;
        string? _description;

        public ReactionTriggerSyntax Parse(SourceLine line, TriggerSourceSyntax source)
        {
            while (context.TryPeekChild(line.Indent, out var body))
            {
                context.Reader.TakeSignificant();
                if (!ParseDirective(body))
                {
                    ParseCodeOrData(body);
                }
            }

            return new(source, _data, _file, _code, line.Location, _description, _produces, _invokes)
            {
                Reads = _reads,
                DirectiveLocations = _directiveLocations
            };
        }

        bool ParseDirective(SourceLine body)
        {
            switch (LineText.FirstWord(body.Content))
            {
                case "runs" when ReactionIdentityParser.IsDeclarationLine(body):
                    ReactionIdentityParser.Misplaced(context, body);
                    return true;
                case "description":
                    ParseDescription(body);
                    return true;
                case FileReferenceParser.Keyword:
                    _file = FileReferenceParser.ParseReplacing(context, body, _file, _directiveLocations);
                    return true;
                case "reads":
                    AddParsed(_reads, ParseReads(body));
                    return true;
                case "produces":
                    AddParsed(_produces, ProducesParser.Parse(context, body));
                    return true;
                case "on" when RefusalPrefixRegex().IsMatch(body.Content):
                    RejectMisplacedRefusal(context, body);
                    return true;
                case "invokes":
                    AddParsed(_invokes, ParseInvokes(context, body));
                    return true;
                default:
                    return false;
            }
        }

        void ParseDescription(SourceLine body)
        {
            var previousDescription = _description;
            _description = DescriptionParser.Parse(context, body, _description, $"Trigger '{body.Content}'");
            if (previousDescription is null && _description is not null)
            {
                _directiveLocations["description"] = body.Location;
            }
        }

        ReadsSyntax? ParseReads(SourceLine body)
        {
            if (body.Content != "reads")
            {
                return ReadsParser.Parse(context, body);
            }

            ReadsParser.RejectChildren(context, body);
            context.Error(
                DiagnosticCodes.InvalidReadsDeclaration,
                "Invalid reads declaration 'reads' - expected 'reads <ReadModel> [as <alias>] [by <value>]'; for a trigger value named 'reads', write '@reads'",
                body.Location);
            return null;
        }

        void ParseCodeOrData(SourceLine body)
        {
            if (CodeBlockParser.IsCodeLine(context, body))
            {
                _code = CodeBlockParser.Parse(context, body);
                return;
            }

            // Anything left with the shape of a name is a value the reaction takes from the occurrence. The
            // directives above are checked first, so a trigger value named after one is written '@file' or '@reads' and
            // the escape is undone on the way in, the same as every other block in the language.
            AddParsed(_data, TriggerParser.ParseData(context, body));
        }
    }
}
