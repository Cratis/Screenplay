// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class OperationParser
{
    internal static AbilitySyntax ParseAbility(ParserContext context, SourceLine header)
    {
        var match = AbilityHeaderRegex().Match(header.Content);
        var name = match.Success ? match.Groups[1].Value : string.Empty;
        var effect = match.Success && match.Groups[2].Success ? match.Groups[2].Value : null;
        if (!match.Success) context.Error(DiagnosticCodes.InvalidSystemDeclaration, "Expected 'ability <Name> [safe | idempotent | once]'.", header.Location);
        else if (effect is not null && !AbilityEffectClasses.All.Contains(effect))
            context.Error(DiagnosticCodes.InvalidAbilityEffectClass, $"Ability '{name}' has effect class '{effect}'; expected safe, idempotent or once.", header.Location);

        var body = new AbilityBody(context, name);
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            body.Read(line);
        }

        return body.Build(effect, header.Location);
    }

    internal static void ParseAbilityReturns(ParserContext context, SourceLine header, string abilityName, List<PropertySyntax> returns)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            if (PropertyLineParser.TryParse(line) is null)
            {
                context.Error(DiagnosticCodes.InvalidSystemDeclaration, "Expected '<field> <Type>' in an ability 'returns' block.", line.Location);
                context.SkipBlock(line.Indent);
                continue;
            }

            var property = PropertyLineParser.Parse(context, line)!;
            ValidateAbilityProperty(context, property, line, "returned field");
            if (!names.Add(property.Name)) context.Error(DiagnosticCodes.DuplicateDeclaration, $"Ability '{abilityName}' already returns '{property.Name}'.", line.Location);
            returns.Add(property);
            RejectChildren(context, line, DiagnosticCodes.InvalidSystemDeclaration, "A returned field cannot have children.");
        }
    }

    static AbilityOutcomeSyntax? ParseAbilityOutcome(ParserContext context, SourceLine header, HashSet<string> seen)
    {
        var match = OutcomeHeaderRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSystemDeclaration, "Expected 'outcome <Name>'.", header.Location);
            context.SkipBlock(header.Indent);
            return null;
        }

        var name = match.Groups[1].Value;
        if (AbilityOutcomes.ReservedOutlets.Contains(name))
            context.Error(DiagnosticCodes.ReservedAbilityOutcomeName, $"Outcome '{name}' is named like a reserved outlet; reserved names are {string.Join(", ", AbilityOutcomes.ReservedOutlets.Order())}.", header.Location);
        if (!seen.Add(name)) context.Error(DiagnosticCodes.DuplicateDeclaration, $"Outcome '{name}' is declared more than once.", header.Location);
        string? description = null;
        var locations = new Dictionary<string, SourceLocation>();
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(line.Content) == "description")
            {
                description = DescriptionParser.Parse(context, line, description, $"Outcome '{name}'", out _);
                locations.TryAdd("description", line.Location);
            }
            else
            {
                context.Error(DiagnosticCodes.InvalidSystemDeclaration, "An outcome accepts only a description and carries no payload.", line.Location);
                context.SkipBlock(line.Indent);
            }
        }

        return new(name, description, header.Location) { DirectiveLocations = locations };
    }

    static void ValidateAbilityProperty(ParserContext context, PropertySyntax property, SourceLine line, string role)
    {
        if (property.IsSubject) context.Error(DiagnosticCodes.InvalidSubjectOwner, $"The subject modifier is only valid on event properties, not ability {role}s (decision 0008: one data-subject model).", line.Location);
        if (property.IsIdentifier || property.IsGenerated) context.Error(DiagnosticCodes.InvalidSystemDeclaration, $"An ability {role} cannot be an identifier or generated property.", line.Location);
    }

    [GeneratedRegex(@"^ability\s+([A-Za-z_]\w*)(?:\s+(\S+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex AbilityHeaderRegex();

    [GeneratedRegex(@"^outcome\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex OutcomeHeaderRegex();

    sealed class AbilityBody(ParserContext context, string name)
    {
        readonly List<PropertySyntax> _inputs = [];
        readonly List<PropertySyntax> _returns = [];
        readonly List<AbilityOutcomeSyntax> _outcomes = [];
        readonly HashSet<string> _inputNames = new(StringComparer.Ordinal);
        readonly HashSet<string> _outcomeNames = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, SourceLocation> _locations = [];
        readonly ImplementationSource _source = new(context);
        string? _description;
        bool _answersLater;
        bool _returnsSeen;

        public void Read(SourceLine line)
        {
            switch (LineText.FirstWord(line.Content))
            {
                case "description":
                    _description = DescriptionParser.Parse(context, line, _description, $"Ability '{name}'", out _);
                    _locations.TryAdd("description", line.Location);
                    break;
                case "answers" when line.Content == "answers later":
                    ReadAnswersLater(line);
                    break;
                case "returns" when line.Content == "returns":
                    ReadReturns(line);
                    break;
                case "outcome":
                    ReadOutcome(line);
                    break;
                default:
                    ReadSourceOrInput(line);
                    break;
            }
        }

        public AbilitySyntax Build(string? effect, SourceLocation location) => new(name, effect, _inputs, _returns, _outcomes, location)
        {
            Description = _description,
            AnswersLater = _answersLater,
            Implementation = _source.Wrapper,
            File = _source.File,
            Code = _source.Code,
            DirectiveLocations = _locations
        };

        void ReadAnswersLater(SourceLine line)
        {
            if (_answersLater) context.Error(DiagnosticCodes.InvalidSystemDeclaration, $"Ability '{name}' repeats 'answers later'.", line.Location);
            _answersLater = true;
            _locations.TryAdd("answersLater", line.Location);
            RejectChildren(context, line, DiagnosticCodes.InvalidSystemDeclaration, "'answers later' cannot have children.");
        }

        void ReadReturns(SourceLine line)
        {
            if (_returnsSeen) context.Error(DiagnosticCodes.InvalidSystemDeclaration, $"Ability '{name}' repeats 'returns'.", line.Location);
            _returnsSeen = true;
            var before = _returns.Count;
            ParseAbilityReturns(context, line, name, _returns);
            if (_returns.Count == before) context.Error(DiagnosticCodes.InvalidSystemDeclaration, $"Ability '{name}' declares 'returns' without a field.", line.Location);
        }

        void ReadOutcome(SourceLine line)
        {
            if (ParseAbilityOutcome(context, line, _outcomeNames) is { } outcome) _outcomes.Add(outcome);
        }

        void ReadSourceOrInput(SourceLine line)
        {
            const string owner = "An ability";
            if (LineText.FirstWord(line.Content) == "implementation")
            {
                _source.ReadWrapper(line, owner);
                return;
            }

            if (_source.TryReadDirect(line, owner, FileReferenceParser.IsDirectiveAmongProperties(line))) return;
            if (PropertyLineParser.TryParse(line) is not null)
            {
                ReadInput(line);
                return;
            }

            context.Error(DiagnosticCodes.InvalidSystemDeclaration, "An ability accepts a description, inputs, answers later, returns, outcomes and an implementation.", line.Location);
            context.SkipBlock(line.Indent);
        }

        void ReadInput(SourceLine line)
        {
            var property = PropertyLineParser.Parse(context, line)!;
            ValidateAbilityProperty(context, property, line, "input");
            if (!_inputNames.Add(property.Name)) context.Error(DiagnosticCodes.DuplicateDeclaration, $"Ability '{name}' already declares input '{property.Name}'.", line.Location);
            _inputs.Add(property);
            RejectChildren(context, line, DiagnosticCodes.InvalidSystemDeclaration, "An ability input cannot have children.");
        }
    }
}
