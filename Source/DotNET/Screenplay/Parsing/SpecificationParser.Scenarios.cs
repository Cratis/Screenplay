// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax.Specifications;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class SpecificationParser
{
    internal static ScenarioSyntax ParseScenario(ParserContext context, SourceLine header)
    {
        var name = ParseScenarioName(context, header, "scenario");
        var setup = new SpecificationBodyState(name);
        var steps = new List<ScenarioStepSyntax>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var diagnosticCount = context.Diagnostics.Count;
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            switch (LineText.FirstWord(line.Content))
            {
                case "description" when steps.Count == 0:
                    setup.Description = DescriptionParser.Parse(context, line, setup.Description, $"Scenario '{name}'");
                    break;
                case "given" when steps.Count == 0 && IsSharedScenarioGiven(line):
                    DispatchGiven(context, line, setup.Given);
                    break;
                case "step":
                    var step = ParseScenarioStep(context, line);
                    CheckScenarioName(context, names, step.Name, "step", step.Location);
                    steps.Add(step);
                    break;
                default:
                    RejectScenarioLine(context, line, "Expected a scenario description, shared 'given' or 'step'.");
                    break;
            }
        }

        if (steps.Count == 0 && name.Length > 0 && context.Diagnostics.Count == diagnosticCount)
        {
            context.Error(DiagnosticCodes.ScenarioNeedsStep, "A scenario requires at least one step.", header.Location);
        }

        var description = setup.Description;
        setup.Description = null;
        return new(name, description, BuildSpecification(context, header, setup), steps, header.Location);
    }

    internal static void CheckScenarioName(ParserContext context, HashSet<string> names, string name, string kind, SourceLocation location)
    {
        if (name.Length > 0 && !names.Add(name))
        {
            context.Error(DiagnosticCodes.DuplicateScenarioName, $"A {kind} named '{name}' is already declared here.", location);
        }
    }

    internal static bool RejectMisplacedScenario(ParserContext context, SourceLine line)
    {
        switch (LineText.FirstWord(line.Content))
        {
            case "scenario":
                RejectScenarioLine(context, line, "A scenario belongs in a feature.");
                return true;
            case "step":
                RejectScenarioLine(context, line, "A step belongs in a scenario.");
                return true;
            default:
                return false;
        }
    }

    static ScenarioStepSyntax ParseScenarioStep(ParserContext context, SourceLine header)
    {
        var name = ParseScenarioName(context, header, "step");
        var body = new SpecificationBodyState(name);
        var diagnosticCount = context.Diagnostics.Count;
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            ParseScenarioStepLine(context, line, body);
        }

        if (!body.When.Declared && name.Length > 0 && context.Diagnostics.Count == diagnosticCount)
        {
            context.Error(DiagnosticCodes.ScenarioStepNeedsOneAction, "A scenario step requires exactly one 'when' action.", header.Location);
        }

        ValidateEventExpectations(context, body);
        return new(name, BuildSpecification(context, header, body), header.Location);
    }

    static void ParseScenarioStepLine(ParserContext context, SourceLine line, SpecificationBodyState body)
    {
        switch (LineText.FirstWord(line.Content))
        {
            case "given" when !body.When.Declared && ScenarioCallerPrefixRegex().IsMatch(line.Content):
                ParseGivenCaller(context, line, body.Given);
                break;
            case "when" when !WhenRedeliveredPrefixRegex().IsMatch(line.Content):
                if (body.When.Declared)
                {
                    context.Error(DiagnosticCodes.ScenarioStepNeedsOneAction, "A scenario step requires exactly one 'when' action.", line.Location);
                    context.SkipBlock(line.Indent);
                }
                else
                {
                    ParseWhenStep(context, line, body);
                }

                break;
            case "then" when body.When.Declared:
                if (!TryParseOperationStep(context, line, body.OperationFailures, body.Then.Operations, body.Then.Compensated))
                {
                    DispatchThen(context, line, body);
                }

                break;
            default:
                RejectScenarioLine(context, line, "Expected an optional 'given caller', one 'when' action and then checkpoints in a scenario step.");
                break;
        }
    }

    static bool IsSharedScenarioGiven(SourceLine line) =>
        ScenarioCallerPrefixRegex().IsMatch(line.Content) ||
        KeywordRegex("given", "clock").IsMatch(line.Content) ||
        KeywordRegex("given", "capture").IsMatch(line.Content) ||
        ReadModelPrefixRegex().IsMatch(line.Content) || GivenRegex().IsMatch(line.Content);

    static string ParseScenarioName(ParserContext context, SourceLine header, string kind)
    {
        var match = ScenarioHeaderRegex().Match(header.Content);
        if (match.Success)
        {
            return match.Groups[1].Value;
        }

        context.Error(DiagnosticCodes.InvalidScenarioDeclaration, $"Expected '{kind} <Name>'.", header.Location);
        return string.Empty;
    }

    static void RejectScenarioLine(ParserContext context, SourceLine line, string message)
    {
        context.Error(DiagnosticCodes.InvalidScenarioDeclaration, message, line.Location);
        context.SkipBlock(line.Indent);
    }

    [GeneratedRegex(@"^given\s+caller\b", RegexOptions.NonBacktracking)]
    private static partial Regex ScenarioCallerPrefixRegex();

    [GeneratedRegex(@"^(?:scenario|step)\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ScenarioHeaderRegex();
}
