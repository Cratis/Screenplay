// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>slice</c> declarations and dispatches to the parsers for each construct in the slice body.
/// </summary>
internal static partial class SliceParser
{
    static readonly string[] _directives =
    [
        "description", "documentation", "file", "purpose", "available", "provide", "shows", "operation", "direction", "public", "event", "command",
        "query", "projection", "graph", "capture", "reaction", "screen", "uses", "template", "constraint", "example", "specification", "readmodel", "reducer"
    ];

    /// <summary>
    /// Parses a slice from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>slice</c> header.</param>
    /// <returns>The parsed <see cref="SliceSyntax"/>.</returns>
    public static SliceSyntax Parse(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        var type = SliceType.StateChange;
        var name = string.Empty;

        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSliceDeclaration, $"Invalid slice declaration '{header.Content}' - expected 'slice <Type> <Name>'", header.Location);
        }
        else
        {
            name = match.Groups[2].Value;
            if (!Enum.TryParse(match.Groups[1].Value, out type))
            {
                context.Error(DiagnosticCodes.UnknownSliceType, $"Unknown slice type '{match.Groups[1].Value}' - expected StateChange, StateView, Automation or Translate", header.Location);
                type = SliceType.StateChange;
            }
        }

        TranslationDirection? direction = null;
        var hasDirection = false;
        string? description = null;
        string? documentation = null;
        SourceLocation? descriptionLocation = null;
        int? descriptionRawLength = null;
        var directiveLocations = new Dictionary<string, SourceLocation>();
        var events = new List<EventSyntax>();
        var operations = new List<OperationSyntax>();
        var commands = new List<CommandSyntax>();
        var queries = new List<QuerySyntax>();
        var projections = new List<ProjectionSyntax>();
        var captures = new List<CaptureSyntax>();
        var reactions = new List<ReactionSyntax>();
        var screens = new List<ScreenSyntax>();
        var usedScreens = new List<UsesScreenSyntax>();
        var constraints = new List<ConstraintSyntax>();
        var specifications = new List<SpecificationSyntax>();
        var examples = new List<SpecificationExampleSyntax>();
        var readModels = new List<ReadModelSyntax>();
        var graphs = new List<GraphSyntax>();
        var graphProjections = new List<GraphProjectionSyntax>();
        var graphQueries = new List<GraphQuerySyntax>();
        var reducers = new List<ReducerSyntax>();
        var templates = new List<TemplateAssignmentSyntax>();
        var purposes = new List<PurposeReferenceSyntax>();
        var provides = new List<ProvideSyntax>();
        var available = new List<AvailableSyntax>();
        var placements = new List<SlicePlacementSyntax>();
        FileReferenceSyntax? file = null;

        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            if (FileReferenceParser.IsDirective(line))
            {
                file = FileReferenceParser.ParseReplacing(context, line, file, directiveLocations);
                continue;
            }

            switch (FirstSliceWord(line.Content))
            {
                case "scenario":
                case "step":
                    SpecificationParser.RejectMisplacedScenario(context, line);
                    break;
                case "runs":
                    ReactionIdentityParser.Misplaced(context, line);
                    break;
                case "description":
                    var previousDescription = description;
                    description = DescriptionParser.Parse(context, line, description, $"Slice '{name}'", out var descriptionSpan);
                    if (previousDescription is null && description is not null)
                    {
                        directiveLocations["description"] = line.Location;
                    }

                    if (descriptionSpan is { } span)
                    {
                        descriptionLocation = span.Location;
                        descriptionRawLength = span.RawLength;
                    }

                    break;
                case "documentation":
                    documentation = DocumentationParser.Parse(context, line, documentation, $"Slice '{name}'", directiveLocations);
                    break;
                case "purpose":
                    PurposeParser.ParseReference(context, line, purposes);
                    break;
                case "available":
                    AvailabilityParser.AddGate(context, line, available);
                    break;
                case "provide":
                    ProvideParser.Parse(context, line, provides);
                    break;
                case "shows":
                    if (SlicePlacementParser.Parse(context, line) is { } placement) placements.Add(placement);
                    break;
                case "operation":
                    operations.Add(OperationParser.Parse(context, line).Operation);
                    break;
                case "direction":
                    var directionMatch = DirectionRegex().Match(line.Content);
                    if (hasDirection || type != SliceType.Translate || !directionMatch.Success)
                    {
                        context.Error(DiagnosticCodes.InvalidSliceDeclaration, "Declare direction inbound or direction outbound once, inside a Translate slice only", line.Location);
                    }
                    else
                    {
                        direction = Enum.Parse<TranslationDirection>(directionMatch.Groups[1].Value, ignoreCase: true);
                        directiveLocations["direction"] = line.Location;
                    }

                    hasDirection = true;
                    break;
                case "public":
                case "event":
                    events.Add(EventParser.Parse(context, line));
                    break;
                case "command":
                    commands.Add(CommandParser.Parse(context, line));
                    break;
                case "query":
                    if (GraphQueryParser.IsGraphHeader(line.Content))
                    {
                        graphQueries.Add(GraphQueryParser.Parse(context, line));
                    }
                    else
                    {
                        queries.Add(QueryParser.Parse(context, line));
                    }

                    break;
                case "projection":
                    if (GraphProjectionParser.IsGraphHeader(line.Content))
                    {
                        graphProjections.Add(GraphProjectionParser.Parse(context, line));
                    }
                    else
                    {
                        projections.Add(ProjectionParser.Parse(context, line));
                    }

                    break;
                case "graph":
                    graphs.Add(GraphParser.Parse(context, line));
                    break;
                case "capture":
                    captures.Add(CaptureParser.Parse(context, line));
                    break;
                case "reaction":
                    reactions.Add(ReactionParser.Parse(context, line));
                    break;
                case "screen":
                    screens.Add(ScreenParser.Parse(context, line));
                    break;
                case "uses" when ScreenAdoptionParser.IsAdoption(line.Content):
                    usedScreens.Add(ScreenAdoptionParser.Parse(context, line));
                    break;
                case "template":
                    if (TemplateAssignmentParser.Parse(context, line) is { } template)
                    {
                        templates.Add(template);
                    }

                    break;
                case "constraint":
                    constraints.Add(ConstraintParser.Parse(context, line));
                    break;
                case "example":
                    examples.Add(SpecificationParser.ParseExample(context, line));
                    break;
                case "specification":
                    specifications.Add(SpecificationParser.Parse(context, line));
                    break;
                case "readmodel":
                    readModels.Add(ReadModelParser.Parse(context, line));
                    break;
                case "reducer":
                    reducers.Add(ReducerParser.Parse(context, line));
                    break;
                default:
                    var keyword = LineText.FirstWord(line.Content);
                    context.Warning(DiagnosticCodes.UnknownSliceDirective, $"Unknown construct '{keyword}' in slice '{name}' - expected {string.Join(", ", _directives)}{NameSuggestions.Suffix(keyword, _directives)}", line.Location);
                    context.SkipBlock(line.Indent);
                    break;
            }
        }

        return new(type, name, events, commands, queries, projections, captures, reactions, screens, constraints, specifications, header.Location, description, readModels, reducers)
        {
            Direction = direction,
            Documentation = documentation,
            Examples = examples,
            Operations = operations,
            File = file,
            DescriptionLocation = descriptionLocation,
            DescriptionRawLength = descriptionRawLength,
            Templates = templates,
            Purposes = purposes,
            Provides = provides,
            UsedScreens = usedScreens,
            Available = available,
            Placements = placements,
            Graphs = graphs,
            GraphProjections = graphProjections,
            GraphQueries = graphQueries,
            DirectiveLocations = directiveLocations
        };
    }

    static string FirstSliceWord(string content)
    {
        var end = content.AsSpan().IndexOfAny(' ', '\t');
        var word = end < 0 ? content : content[..end];

        // Only the new metadata forms use tab-separated dispatch. Changing the shared helper would
        // reinterpret legacy property-shaped directives elsewhere (notably command responses).
        return word == "public" || word == "direction" ? word : LineText.FirstWord(content);
    }

    [GeneratedRegex(@"^direction\s+(inbound|outbound)$", RegexOptions.NonBacktracking)]
    private static partial Regex DirectionRegex();

    [GeneratedRegex(@"^slice\s+([A-Za-z]\w*)\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();
}
