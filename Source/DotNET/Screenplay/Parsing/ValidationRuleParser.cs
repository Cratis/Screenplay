// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses declarative validation rule lines, such as <c>reason max 500 message "Too long"</c>.
/// </summary>
internal static partial class ValidationRuleParser
{
    static readonly string[] _clockComparisons = [">", ">=", "<", "<=", "==", "!="];

    static readonly Dictionary<string, ValidationRuleKind> _operandKinds = new(StringComparer.Ordinal)
    {
        ["max"] = ValidationRuleKind.Max,
        ["min"] = ValidationRuleKind.Min,
        [">"] = ValidationRuleKind.GreaterThan,
        [">="] = ValidationRuleKind.GreaterThanOrEqual,
        ["<"] = ValidationRuleKind.LessThan,
        ["<="] = ValidationRuleKind.LessThanOrEqual,
        ["=="] = ValidationRuleKind.Equal,
        ["!="] = ValidationRuleKind.NotEqual,
        ["length =="] = ValidationRuleKind.Length,
        ["matches"] = ValidationRuleKind.Matches,
        ["contains"] = ValidationRuleKind.Contains,
        ["not contains"] = ValidationRuleKind.NotContains,
        ["starts with"] = ValidationRuleKind.StartsWith,
        ["ends with"] = ValidationRuleKind.EndsWith,
        ["decimals <="] = ValidationRuleKind.DecimalPlaces,
        ["all >"] = ValidationRuleKind.AllGreaterThan,
        ["all >="] = ValidationRuleKind.AllGreaterThanOrEqual
    };

    /// <summary>
    /// Parses a validation rule line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="line">The <see cref="SourceLine"/> holding the rule.</param>
    /// <param name="owner"></param>
    /// <returns>The parsed <see cref="ValidationRuleSyntax"/>, or <c>null</c> when the rule is malformed.</returns>
    public static ValidationRuleSyntax? Parse(ParserContext context, SourceLine line, ValidationOwnerKind owner)
    {
        var (withSeverity, message) = SplitMessage(line.Content);
        if (!TrySplitSeverity(context, line, withSeverity, out var content, out var severity))
        {
            return null;
        }

        var match = RuleRegex().Match(content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidValidationRule, $"Invalid validation rule '{line.Content}'", line.Location);
            return null;
        }

        var property = match.Groups[1].Value;
        var rule = match.Groups[2].Value;
        var (kind, value) = ParseRule(context, rule, line, clockOperands: owner == ValidationOwnerKind.Command);
        if (kind is null)
        {
            return null;
        }

        var (file, code, implementation) = kind == ValidationRuleKind.Rule ? ParseImplementation(context, line, owner == ValidationOwnerKind.Command) : (null, null, null);
        return new(property, kind.Value, value, message, line.Location, file, code) { Severity = severity, Implementation = implementation };
    }

    /// <summary>
    /// Parses a validation rule line without a property subject - the form used on concepts, where the
    /// concept's own value is implied and represented as <see cref="ValidationRuleSyntax.ConceptValue"/>.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="line">The <see cref="SourceLine"/> holding the rule.</param>
    /// <returns>The parsed <see cref="ValidationRuleSyntax"/>, or <c>null</c> when the rule is malformed.</returns>
    public static ValidationRuleSyntax? ParseImpliedSubject(ParserContext context, SourceLine line)
    {
        var (withSeverity, message) = SplitMessage(line.Content);
        if (!TrySplitSeverity(context, line, withSeverity, out var content, out var severity))
        {
            return null;
        }

        var (kind, value) = ParseRule(context, content, line, clockOperands: false);
        if (kind is null)
        {
            return null;
        }

        var (file, code, _) = kind == ValidationRuleKind.Rule ? ParseImplementation(context, line, false) : (null, null, null);
        return new(ValidationRuleSyntax.ConceptValue, kind.Value, value, message, line.Location, file, code) { Severity = severity };
    }

    /// <summary>
    /// Recognizes a property rule before an ambiguous <c>file</c> line is claimed as an include.
    /// </summary>
    /// <param name="line">The candidate property rule.</param>
    /// <returns>Whether its operand starts with validation syntax, even when its arguments are invalid.</returns>
    internal static bool HasRuleOperand(SourceLine line)
    {
        var match = RuleRegex().Match(line.Content);
        if (!match.Success) return false;
        return StartsWithRuleOperand(match.Groups[2].Value);
    }

    /// <summary>
    /// Recognizes a declarative predicate - the operand of a rule line without its property - including any
    /// <c>message</c> or <c>severity</c> suffix. A named <c>rule &lt;Name&gt;</c> is not a declarative predicate.
    /// </summary>
    /// <param name="rule">The text after the property, or the whole line of a concept rule.</param>
    /// <returns>Whether the text starts with a declarative validation predicate.</returns>
    internal static bool IsDeclarativePredicate(string rule) =>
        StartsWithRuleOperand(rule) && LineText.FirstWord(rule) != "rule";

    static bool StartsWithRuleOperand(string rule) =>
        (LineText.FirstWord(rule) == "not" && LineText.FirstWord(rule["not".Length..].TrimStart()) == "empty") ||
        LineText.FirstWord(rule) == "checksum" || OperandRegex().IsMatch(rule);

    static (string Content, string? Message) SplitMessage(string content)
    {
        var match = MessageRegex().Match(content);
        if (!match.Success)
        {
            return (content, null);
        }

        var message = match.Groups[1].Success ? StringLiteral.Unescape(match.Groups[1].Value) : match.Groups[2].Value;
        return (content[..match.Index].TrimEnd(), message);
    }

    static bool TrySplitSeverity(ParserContext context, SourceLine line, string text, out string content, out ValidationSeverity severity)
    {
        content = text;
        severity = ValidationSeverity.Error;
        var match = SeverityRegex().Match(text);
        if (!match.Success)
        {
            return true;
        }

        content = text[..match.Index].TrimEnd();
        severity = match.Groups[1].Value switch
        {
            "information" => ValidationSeverity.Information,
            "warning" => ValidationSeverity.Warning,
            "error" => ValidationSeverity.Error,
            _ => (ValidationSeverity)(-1)
        };
        if (severity != (ValidationSeverity)(-1))
        {
            return true;
        }

        context.Error(DiagnosticCodes.InvalidValidationSeverity, $"Unknown validation severity '{match.Groups[1].Value}' - expected information, warning or error", line.Location);
        return false;
    }

    // Only a command property rule may compare with a clock operand (decision 0107, item 1); a concept rule keeps its ordinary value.
    static (ValidationRuleKind? Kind, ExpressionSyntax? Value) ParseRule(ParserContext context, string rule, SourceLine line, bool clockOperands)
    {
        if (rule == "not empty")
        {
            return (ValidationRuleKind.NotEmpty, null);
        }

        if (LineText.FirstWord(rule) == "checksum")
        {
            return ParseChecksum(context, rule, line);
        }

        var operand = OperandRegex().Match(rule);
        var ruleOperator = Operator(operand);
        if (!operand.Success)
        {
            context.Error(DiagnosticCodes.InvalidValidationRule, $"Invalid validation rule '{line.Content}'", line.Location);
            return (null, null);
        }

        if (ruleOperator == "rule")
        {
            return ParseNamedRule(context, operand.Groups[3].Value.Trim(), line);
        }

        return ParseOperandRule(context, operand, line, clockOperands);
    }

    static string Operator(Match operand) => operand.Groups[1].Success ? operand.Groups[1].Value : operand.Groups[2].Value;

    static (ValidationRuleKind? Kind, ExpressionSyntax? Value) ParseOperandRule(ParserContext context, Match operand, SourceLine line, bool clockOperands)
    {
        var ruleOperator = Operator(operand);
        var text = operand.Groups[3].Value;
        var value = clockOperands && _clockComparisons.Contains(ruleOperator, StringComparer.Ordinal)
            ? ParseClockComparisonValue(context, text, line)
            : new RuleValue(ExpressionParser.ParseMappingSource(context, text, line.Location));
        if (value is not { } parsed)
        {
            return (null, null);
        }

        if (!_operandKinds.TryGetValue(ruleOperator, out var kind))
        {
            context.Error(DiagnosticCodes.UnknownValidationRule, $"Unknown validation rule '{ruleOperator}'", line.Location);
            return (null, null);
        }

        return (kind, parsed.Expression);
    }

    // The right operand of a comparison rule: a clock offset or 'date of' one (decisions 0106 and 0107), otherwise an ordinary value.
    // Bare 'today' and 'now' stay paths, so a command property of that name still wins in the binder. Null means malformed, already diagnosed.
    static RuleValue? ParseClockComparisonValue(ParserContext context, string text, SourceLine line)
    {
        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var position = 0;
        var operands = new ClockOperandParser(context, tokens, line.Location);
        var clock = operands.TryParse(ref position);
        if (operands.Malformed) return null;
        if (clock is null) return new(ExpressionParser.ParseMappingSource(context, text, line.Location));
        if (position == tokens.Length) return new(clock);

        context.Error(DiagnosticCodes.InvalidValidationRule, $"Invalid validation rule '{line.Content}'", line.Location);
        return null;
    }

    /// <summary>
    /// Parses a <c>rule &lt;Name&gt;</c> - a named predicate whose logic the document does not express.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="name">The predicate name.</param>
    /// <param name="line">The <see cref="SourceLine"/> the rule came from.</param>
    /// <returns>The rule kind and the name, or <c>null</c> when the name is not an identifier.</returns>
    /// <remarks>
    /// The name is a reference into the implementation, not a declared entity - nothing resolves it. It is
    /// there so a reader can tell that a constraint exists and what it is called, rather than seeing a
    /// property that appears to carry no further rules.
    /// </remarks>
    static (ValidationRuleKind? Kind, ExpressionSyntax? Value) ParseNamedRule(ParserContext context, string name, SourceLine line)
    {
        if (!NameRegex().IsMatch(name))
        {
            context.Error(DiagnosticCodes.InvalidRuleName, $"Invalid rule name '{name}' in '{line.Content}' - expected 'rule <Name>' with an identifier", line.Location);
            return (null, null);
        }

        return (ValidationRuleKind.Rule, new PathExpressionSyntax(name, line.Location));
    }

    /// <summary>
    /// Parses the optional nested implementation of a <c>rule &lt;Name&gt;</c> - a <c>file</c> reference or an
    /// inline code block giving the named predicate a body the document carries, instead of leaving its logic
    /// entirely outside the document.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="ruleLine">The consumed <see cref="SourceLine"/> holding the rule.</param>
    /// <param name="commandOwner"></param>
    /// <returns>The <see cref="FileReferenceSyntax"/> or <see cref="CodeBlockSyntax"/> found, or both <c>null</c> when the rule stays a bare name.</returns>
    static (FileReferenceSyntax? File, CodeBlockSyntax? Code, ImplementationSyntax? Implementation) ParseImplementation(ParserContext context, SourceLine ruleLine, bool commandOwner)
    {
        if (!context.TryPeekChild(ruleLine.Indent, out var body))
        {
            return (null, null, null);
        }

        context.Reader.TakeSignificant();
        var wrapped = commandOwner && LineText.FirstWord(body.Content) == "implementation";
        (FileReferenceSyntax? File, CodeBlockSyntax? Code, ImplementationSyntax? Implementation) source = (null, null, null);
        if (wrapped) source = ImplementationParser.ParseWrapper(context, body);
        else if (FileReferenceParser.IsDirective(body)) source.File = FileReferenceParser.Parse(context, body);
        else if (CodeBlockParser.IsCodeLine(context, body)) source.Code = CodeBlockParser.Parse(context, body);
        if (!wrapped && source.File is null && source.Code is null)
        {
            context.Error(DiagnosticCodes.UnknownRuleImplementationDirective, $"Unexpected '{body.Content}' in rule implementation - expected 'file <path>' or an inline code block", body.Location);
            context.SkipBlock(body.Indent);
        }

        // Only new wrapped forms change recovery. Legacy direct forms retain their existing behavior.
        while (context.TryPeekChild(ruleLine.Indent, out var extra) && (wrapped || (commandOwner && LineText.FirstWord(extra.Content) == "implementation")))
        {
            context.Reader.TakeSignificant();
            context.Error(
                wrapped && LineText.FirstWord(extra.Content) == "implementation" ? DiagnosticCodes.InvalidImplementationBlock : DiagnosticCodes.ConflictingImplementationSources,
                "A named rule has one implementation wrapper and cannot mix wrapped and direct sources.",
                extra.Location);
            if (CodeBlockParser.IsCodeLine(context, extra)) CodeBlockParser.Parse(context, extra);
            else context.SkipBlock(extra.Indent);
        }

        return source;
    }

    [GeneratedRegex(@"\bseverity\s+(\S+)$", RegexOptions.NonBacktracking)]
    private static partial Regex SeverityRegex();

    [GeneratedRegex("\\bmessage\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\S*))$", RegexOptions.NonBacktracking)]
    private static partial Regex MessageRegex();

    [GeneratedRegex(@"^([\w.]+)\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex RuleRegex();

    [GeneratedRegex(@"^(?:(not empty|matches|not contains|contains|starts with|ends with|max|min|rule)(?:\s+|$)|(length ==|decimals <=|all >=|all >|>=|<=|==|!=|>|<)\s*)(.*)$", RegexOptions.NonBacktracking)]
    private static partial Regex OperandRegex();

    [GeneratedRegex(@"^[A-Za-z_]\w*$", RegexOptions.NonBacktracking)]
    private static partial Regex NameRegex();

    readonly record struct RuleValue(ExpressionSyntax? Expression);
}
