// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>reaction</c> declarations with the triggers that set them off.
/// </summary>
/// <remarks>
/// A trigger states intent on its own - a clause with no body says the reaction runs when that happens. A
/// <c>file</c> reference or an inline code block is realization metadata a slice gains once it is
/// implemented, never something the author must invent to make the document parse.
/// </remarks>
internal static partial class ReactionParser
{
    /// <summary>
    /// Parses a reaction from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>reaction</c> header.</param>
    /// <returns>The parsed <see cref="ReactionSyntax"/>.</returns>
    public static ReactionSyntax Parse(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidReactionDeclaration, $"Invalid reaction declaration '{header.Content}' - expected 'reaction <Name>'", header.Location);
        }

        var name = match.Groups[1].Value;
        var triggers = new List<ReactionTriggerSyntax>();
        string? description = null;
        string? documentation = null;
        ConditionSyntax? where = null;
        ObserverFilterSyntax? from = null;
        ReactionIdentitySyntax? runsAs = null;
        var identityDeclared = false;
        var directiveLocations = new Dictionary<string, SourceLocation>();

        // Whether the body already told the author something is wrong. A reaction whose only trigger is
        // misspelled has no trigger, but saying so as well turns one mistake into two diagnostics and points
        // the second at the header rather than at the line to fix.
        var reported = false;

        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            var keyword = LineText.FirstWord(line.Content);
            if (keyword == "description")
            {
                var previousDescription = description;
                description = DescriptionParser.Parse(context, line, description, $"Reaction '{name}'");
                if (previousDescription is null && description is not null)
                {
                    directiveLocations["description"] = line.Location;
                }

                continue;
            }

            if (keyword == "documentation")
            {
                documentation = DocumentationParser.Parse(context, line, documentation, $"Reaction '{name}'", directiveLocations);
                continue;
            }

            if (keyword == "from")
            {
                from = ObserverFilterParser.Parse(context, line, from);
                continue;
            }
            if (keyword == "runs")
            {
                runsAs = ReactionIdentityParser.Parse(context, line, identityDeclared) ?? runsAs;
                identityDeclared = true;
                continue;
            }

            if (keyword == "where")
            {
                var previousWhere = where;
                where = ParseWhere(context, line, where, name);
                if (previousWhere is null && where is not null)
                {
                    directiveLocations["where"] = line.Location;
                }

                continue;
            }

            if (RefusalPrefixRegex().IsMatch(line.Content))
            {
                context.Error(DiagnosticCodes.InvalidRefusalBranch, "A refusal branch belongs inside 'invokes <Command>'.", line.Location);
                context.SkipBlock(line.Indent);
                reported = true;
                continue;
            }

            if (!TriggerParser.ClauseKeywords.Contains(keyword))
            {
                context.Error(
                    DiagnosticCodes.InvalidReactionTrigger,
                    $"Expected a trigger in reaction body, got '{line.Content}' - a reaction is set off by 'when <Name>', 'every <n> <unit>' or 'at <HH:mm>'",
                    line.Location);
                context.SkipBlock(line.Indent);
                reported = true;
                continue;
            }

            if (TriggerParser.ParseSource(context, line) is not { } source)
            {
                reported = true;
                continue;
            }

            if (triggers.Exists(existing => SameSource(existing.Source, source)))
            {
                context.Error(
                    DiagnosticCodes.DuplicateReactionTrigger,
                    $"Reaction '{name}' already declares '{line.Content}' - a second says nothing the first did not",
                    line.Location);
                context.SkipBlock(line.Indent);
                continue;
            }

            triggers.Add(ParseTrigger(context, line, source));
        }

        if (triggers.Count == 0 && !reported)
        {
            context.Error(DiagnosticCodes.ReactionWithoutTrigger, $"Reaction '{name}' must declare at least one trigger - nothing sets it off", header.Location);
        }

        return new(name, triggers, header.Location, description, where) { Documentation = documentation, From = from, RunsAs = runsAs, DirectiveLocations = directiveLocations };
    }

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

        var mappings = new List<PropertyMappingSyntax>();
        var refusals = new List<InvocationRefusalSyntax>();
        var branches = new List<InvocationBranchSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (ReactionIdentityParser.IsDeclarationLine(child))
            {
                ReactionIdentityParser.Misplaced(context, child);
                continue;
            }

            if (BranchRegex().Match(child.Content) is { Success: true } branchMatch && !branchMatch.Groups[1].Value.StartsWith("refus", StringComparison.Ordinal))
            {
                if (!allowBranches)
                {
                    context.Error(DiagnosticCodes.InvocationBranchesNotAllowed, $"'{child.Content}' is not allowed here - this invocation takes no result branches.", child.Location);
                    context.SkipBlock(child.Indent);
                }
                else if (ParseBranch(context, child, branchMatch.Groups[1].Value) is { } branch)
                {
                    branches.Add(branch);
                }

                continue;
            }

            if (RefusalPrefixRegex().IsMatch(child.Content))
            {
                if (ParseRefusal(context, child) is { } refusal) refusals.Add(refusal);
                continue;
            }

            var mapping = MappingRegex().Match(child.Content);
            if (!mapping.Success && StructuredBlockParser.TryParseMapping(context, child, out var structured))
            {
                mappings.Add(structured);
                continue;
            }

            if (!mapping.Success)
            {
                context.Error(DiagnosticCodes.InvalidPropertyMapping, $"Invalid property mapping '{child.Content}' - expected '<property> = <source>'", child.Location, DiagnosticArguments.Empty.With("text", DiagnosticArgument.Text(child.Content)));
                continue;
            }

            mappings.Add(ExpressionParser.ParseMapping(context, LineText.Unescape(mapping.Groups[1].Value), mapping.Groups[2], child));
        }

        return new(match.Groups[1].Value, mappings, line.Location) { OnRefused = refusals, Branches = branches };
    }

    // Two triggers are the same when they name the same occurrence, wherever in the file they were written -
    // the records carry their source location, so plain equality would call two identical clauses different.
    static bool SameSource(TriggerSourceSyntax left, TriggerSourceSyntax right) => (left, right) switch
    {
        (NamedTriggerSourceSyntax first, NamedTriggerSourceSyntax second) => first.Name == second.Name,
        (IntervalTriggerSourceSyntax first, IntervalTriggerSourceSyntax second) => first.Amount == second.Amount && first.Unit == second.Unit,
        (ScheduleTriggerSourceSyntax first, ScheduleTriggerSourceSyntax second) =>
            first.Time == second.Time && first.DayOfWeek == second.DayOfWeek && first.DayOfMonth == second.DayOfMonth,
        _ => false
    };

    static ConditionSyntax? ParseWhere(ParserContext context, SourceLine line, ConditionSyntax? existing, string name)
    {
        var match = WhereRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.ExpectedCondition, $"Invalid condition '{line.Content}' - expected 'where <condition>'", line.Location);
            return existing;
        }

        if (existing is not null)
        {
            context.Error(
                DiagnosticCodes.DuplicateReactionCondition,
                $"Reaction '{name}' already declares a condition - write one condition, using 'and' or 'or' to combine",
                line.Location);
            return existing;
        }

        return ConditionParser.Parse(context, match.Groups[1].Value, line.Location) ?? existing;
    }

    static ReactionTriggerSyntax ParseTrigger(ParserContext context, SourceLine line, TriggerSourceSyntax source)
    {
        FileReferenceSyntax? file = null;
        CodeBlockSyntax? code = null;
        string? description = null;
        var data = new List<TriggerDataSyntax>();
        var reads = new List<ReadsSyntax>();
        var directiveLocations = new Dictionary<string, SourceLocation>();
        var produces = new List<ProducesSyntax>();
        var invokes = new List<InvokesSyntax>();

        while (context.TryPeekChild(line.Indent, out var body))
        {
            context.Reader.TakeSignificant();
            switch (LineText.FirstWord(body.Content))
            {
                case "runs" when ReactionIdentityParser.IsDeclarationLine(body):
                    ReactionIdentityParser.Misplaced(context, body);
                    continue;
                case "description":
                    var previousDescription = description;
                    description = DescriptionParser.Parse(context, body, description, $"Trigger '{body.Content}'");
                    if (previousDescription is null && description is not null)
                    {
                        directiveLocations["description"] = body.Location;
                    }

                    continue;
                case FileReferenceParser.Keyword:
                    file = FileReferenceParser.ParseReplacing(context, body, file, directiveLocations);
                    continue;
                case "reads":
                    if (body.Content == "reads")
                    {
                        ReadsParser.RejectChildren(context, body);
                        context.Error(
                            DiagnosticCodes.InvalidReadsDeclaration,
                            "Invalid reads declaration 'reads' - expected 'reads <ReadModel> [as <alias>] [by <value>]'; for a trigger value named 'reads', write '@reads'",
                            body.Location);
                        continue;
                    }

                    if (ReadsParser.Parse(context, body) is { } read)
                    {
                        reads.Add(read);
                    }

                    continue;
                case "produces":
                    if (ProducesParser.Parse(context, body) is { } produced)
                    {
                        produces.Add(produced);
                    }

                    continue;
                case "on" when RefusalPrefixRegex().IsMatch(body.Content):
                    context.Error(DiagnosticCodes.InvalidRefusalBranch, "A refusal branch belongs inside 'invokes <Command>'.", body.Location);
                    context.SkipBlock(body.Indent);
                    continue;
                case "invokes":
                    if (ParseInvokes(context, body) is { } invoked)
                    {
                        invokes.Add(invoked);
                    }

                    continue;
            }

            if (CodeBlockParser.IsCodeLine(context, body))
            {
                code = CodeBlockParser.Parse(context, body);
                continue;
            }

            // Anything left with the shape of a name is a value the reaction takes from the occurrence. The
            // directives above are checked first, so a trigger value named after one is written '@file' or '@reads' and
            // the escape is undone on the way in, the same as every other block in the language.
            if (TriggerParser.ParseData(context, body) is { } datum)
            {
                data.Add(datum);
            }
        }

        return new(source, data, file, code, line.Location, description, produces, invokes)
        {
            Reads = reads,
            DirectiveLocations = directiveLocations
        };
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

    static InvocationRefusalSyntax? ParseRefusal(ParserContext context, SourceLine line)
    {
        var match = RefusalRegex().Match(line.Content);
        if (!match.Success || (match.Groups[2].Success && match.Groups[1].Value != "constraint"))
        {
            context.Error(DiagnosticCodes.InvalidRefusalBranch, "Expected 'on refused [by validation | by constraint [<Name>] | by authorization]'.", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var produces = new List<ProducesSyntax>();
        var acknowledge = false;
        var reported = false;
        var locations = new Dictionary<string, SourceLocation>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (ReactionIdentityParser.IsDeclarationLine(child))
            {
                ReactionIdentityParser.Misplaced(context, child);
                reported = true;
                continue;
            }

            if (child.Content == "acknowledge")
            {
                if (acknowledge || produces.Count > 0 || context.TryPeekChild(child.Indent, out _))
                {
                    context.Error(DiagnosticCodes.InvalidRefusalBranchBody, "A refusal branch contains 'acknowledge' alone or one or more 'produces' blocks.", child.Location);
                    reported = true;
                }

                acknowledge = true;
                locations.TryAdd("acknowledge", child.Location);
                context.SkipBlock(child.Indent);
            }
            else if (LineText.FirstWord(child.Content) == "produces")
            {
                if (acknowledge)
                {
                    context.Error(DiagnosticCodes.InvalidRefusalBranchBody, "A refusal branch cannot combine 'acknowledge' and 'produces'.", child.Location);
                    reported = true;
                }

                if (ProducesParser.Parse(context, child) is { } produced) produces.Add(produced);
                else reported = true;
            }
            else
            {
                context.Error(DiagnosticCodes.InvalidRefusalBranchBody, "Expected 'acknowledge' or 'produces <Event>' in a refusal branch.", child.Location);
                context.SkipBlock(child.Indent);
                reported = true;
            }
        }

        if (!acknowledge && produces.Count == 0 && !reported)
        {
            context.Error(DiagnosticCodes.InvalidRefusalBranchBody, "A refusal branch must acknowledge or produce an event.", line.Location);
        }

        return new(match.Groups[1].Success ? match.Groups[1].Value : "any", match.Groups[2].Success ? match.Groups[2].Value : null, acknowledge, produces, line.Location)
        {
            DirectiveLocations = locations
        };
    }

    [GeneratedRegex(@"^on\s+refused\b(?:$|\s+by\b)", RegexOptions.NonBacktracking)]
    private static partial Regex RefusalPrefixRegex();

    [GeneratedRegex(@"^on\s+refused(?:\s+by\s+(validation|constraint|authorization)(?:\s+([A-Za-z_]\w*(?:\.\w+)*))?)?$", RegexOptions.NonBacktracking)]
    private static partial Regex RefusalRegex();

    [GeneratedRegex(@"^on\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex BranchRegex();

    [GeneratedRegex(@"^reaction\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^where\s+(\S.*)$", RegexOptions.NonBacktracking)]
    private static partial Regex WhereRegex();

    [GeneratedRegex(@"^invokes\s+([A-Z]\w*(?:\.[A-Z]\w*)?)$", RegexOptions.NonBacktracking)]
    private static partial Regex InvokesRegex();

    [GeneratedRegex(@"^(@?[\w.]+)\s*=(?:\s+(?<2>.+)|(?<2>[^=>\n].*))$", RegexOptions.NonBacktracking)]
    private static partial Regex MappingRegex();
}
