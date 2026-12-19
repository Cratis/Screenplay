// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Printing;

/// <summary>
/// Renders the single-line, self-contained pieces of Screenplay syntax to text - expressions, conditions,
/// type references and the operand forms of validation and capture triggers.
/// </summary>
/// <remarks>
/// These are pure functions from a syntax node to its surface text, kept separate from the indentation
/// aware <see cref="ScreenplayPrinter"/> so each concern stays cohesive.
/// </remarks>
internal static partial class ScreenplaySyntaxText
{
    /// <summary>
    /// Renders an <see cref="ExpressionSyntax"/> to its surface form.
    /// </summary>
    /// <param name="expression">The <see cref="ExpressionSyntax"/> to render.</param>
    /// <returns>The rendered expression text.</returns>
    public static string Expression(ExpressionSyntax expression) => Expression(expression, NumericMode.Legacy);

    /// <summary>
    /// Renders a <see cref="TypeRefSyntax"/> including its collection and optional suffixes.
    /// </summary>
    /// <param name="type">The <see cref="TypeRefSyntax"/> to render.</param>
    /// <returns>The rendered type reference text.</returns>
    public static string TypeRef(TypeRefSyntax type) =>
        $"{type.Name}{(type.IsCollection ? "[]" : string.Empty)}{(type.IsOptional ? " optional" : string.Empty)}";

    /// <summary>
    /// Renders the return type of a <see cref="QuerySyntax"/>, prefixed with <c>observable</c> when the
    /// query is a live read rather than a one-shot one.
    /// </summary>
    /// <param name="query">The <see cref="QuerySyntax"/> to render the return type of.</param>
    /// <returns>The rendered return type text.</returns>
    public static string QueryReturnType(QuerySyntax query)
    {
        if (query.IsObservable)
        {
            return $"{QuerySyntax.ObservableModifier} {TypeRef(query.ReturnType)}";
        }

        // "observable optional" means a live query of the type named optional.
        return query.ReturnType.Name == QuerySyntax.ObservableModifier && query.ReturnType is { IsOptional: true, IsCollection: false }
            ? "observable?"
            : TypeRef(query.ReturnType);
    }

    /// <summary>
    /// Renders a <see cref="QueryParameterSyntax"/> - its name, type and optional <c>from</c> source.
    /// </summary>
    /// <param name="parameter">The <see cref="QueryParameterSyntax"/> to render.</param>
    /// <returns>The rendered parameter text, without the leading <c>by</c> or <c>filter</c> keyword.</returns>
    public static string QueryParameter(QueryParameterSyntax parameter)
    {
        var declaration = $"{parameter.Name} {TypeRef(parameter.Type)}";
        return parameter.Source is null ? declaration : $"{declaration} from {ExpressionCore(parameter.Source)}";
    }

    /// <summary>Prints a query filter, including its optional matching condition.</summary>
    /// <param name="filter">The query filter.</param>
    /// <returns>The filter's expression text.</returns>
    public static string QueryFilter(QueryParameterSyntax filter) =>
        QueryParameter(filter) + (filter.Matching is { } match ? $" matching {Condition(match)}" : string.Empty);

    /// <summary>
    /// Renders a <see cref="TriggerSourceSyntax"/> - the line a reaction's trigger clause opens with.
    /// </summary>
    /// <param name="source">The <see cref="TriggerSourceSyntax"/> to render.</param>
    /// <returns>The rendered trigger text, including its leading keyword.</returns>
    /// <exception cref="UnsupportedSyntaxForPrinting"></exception>
    public static string TriggerSource(TriggerSourceSyntax source) => source switch
    {
        NamedTriggerSourceSyntax named => $"when {named.Name}",
        IntervalTriggerSourceSyntax interval => $"every {interval.Amount} {IntervalUnitText(interval.Amount, interval.Unit)}",
        ScheduleTriggerSourceSyntax schedule => Schedule(schedule),
        _ => throw Unsupported("trigger source", source)
    };

    /// <summary>
    /// Renders a <c>produces when</c> <see cref="ConditionSyntax"/> to its surface form.
    /// </summary>
    /// <param name="condition">The <see cref="ConditionSyntax"/> to render.</param>
    /// <returns>The rendered condition text.</returns>
    /// <exception cref="UnsupportedSyntaxForPrinting"></exception>
    public static string Condition(ConditionSyntax condition) => condition switch
    {
        ComparisonConditionSyntax comparison => $"{(comparison.LeftExpression is null ? comparison.Left : ExpressionCore(comparison.LeftExpression))} {Comparison(comparison.Operator)} {ExpressionCore(comparison.Right)}",
        LogicalConditionSyntax logical => Combined(
            Condition(logical.Left),
            OperatorOf(logical.Left),
            logical.Operator,
            Condition(logical.Right),
            OperatorOf(logical.Right)),
        _ => throw Unsupported("condition", condition)
    };

    /// <summary>
    /// Renders a <see cref="PolicyConditionSyntax"/> to its surface form.
    /// </summary>
    /// <param name="condition">The <see cref="PolicyConditionSyntax"/> to render.</param>
    /// <returns>The rendered policy condition text.</returns>
    /// <exception cref="UnsupportedSyntaxForPrinting"></exception>
    public static string PolicyCondition(PolicyConditionSyntax condition) => condition switch
    {
        AuthenticatedConditionSyntax => "authenticated",
        AnonymousConditionSyntax => "anonymous",
        RoleConditionSyntax role => $"role {StringLiteral.Quote(role.Role)}",
        GroupConditionSyntax group => $"group {StringLiteral.Quote(group.Group)}",
        NotPolicyConditionSyntax not => not.Operand is LogicalPolicyConditionSyntax
            ? $"not ({PolicyCondition(not.Operand)})"
            : $"not {PolicyCondition(not.Operand)}",
        ClaimConditionSyntax claim => ClaimCondition(claim),
        StateConditionSyntax state => Condition(state.Comparison),
        LogicalPolicyConditionSyntax logical => Combined(
            PolicyCondition(logical.Left),
            OperatorOf(logical.Left),
            logical.Operator,
            PolicyCondition(logical.Right),
            OperatorOf(logical.Right)),
        _ => throw Unsupported("policy condition", condition)
    };

    /// <summary>
    /// Renders what an <c>authorize</c> requires to its surface form.
    /// </summary>
    /// <param name="requirement">The <see cref="PolicyRequirementSyntax"/> to render.</param>
    /// <returns>The rendered requirement text.</returns>
    /// <exception cref="UnsupportedSyntaxForPrinting"></exception>
    public static string PolicyRequirement(PolicyRequirementSyntax requirement) => requirement switch
    {
        PolicyReferenceSyntax reference => reference.Name,
        LogicalPolicyRequirementSyntax logical => Combined(
            PolicyRequirement(logical.Left),
            OperatorOf(logical.Left),
            logical.Operator,
            PolicyRequirement(logical.Right),
            OperatorOf(logical.Right)),
        _ => throw Unsupported("policy requirement", requirement)
    };

    /// <summary>
    /// Renders an availability requirement as the keyword that introduces it, <c>for</c>, <c>when</c> or <c>with</c>,
    /// followed by its text, the way it is written after <c>available</c> or on an <c>availability</c> line.
    /// </summary>
    /// <param name="requirement">The <see cref="AvailabilityRequirementSyntax"/> to render.</param>
    /// <returns>The rendered requirement.</returns>
    /// <exception cref="UnsupportedSyntaxForPrinting"></exception>
    public static string AvailabilityRequirement(AvailabilityRequirementSyntax requirement) => requirement switch
    {
        ConditionAvailabilityRequirementSyntax condition => $"when {Condition(condition.Condition)}",
        _ when AvailabilityRequirementSyntax.Leaves<AudienceAvailabilityRequirementSyntax>(requirement).Any() && AvailabilityLeafCount(requirement) == AvailabilityRequirementSyntax.Leaves<AudienceAvailabilityRequirementSyntax>(requirement).Count() =>
            $"for {AvailabilityNames(requirement)}",
        _ when AvailabilityRequirementSyntax.Leaves<AvailabilityReferenceSyntax>(requirement).Any() && AvailabilityLeafCount(requirement) == AvailabilityRequirementSyntax.Leaves<AvailabilityReferenceSyntax>(requirement).Count() =>
            $"with {AvailabilityNames(requirement)}",
        _ => throw Unsupported("availability requirement", requirement)
    };

    /// <summary>
    /// Renders the body of a declarative validation rule - everything after the property name.
    /// </summary>
    /// <param name="rule">The <see cref="ValidationRuleSyntax"/> to render.</param>
    /// <returns>The rendered rule text including any message.</returns>
    public static string ValidationRule(ValidationRuleSyntax rule)
    {
        var head = $"{rule.Property} {ValidationRuleBody(rule)}{Severity(rule.Severity)}";
        return rule.Message is null ? head : $"{head} message {LocalizableString(rule.Message)}";
    }

    /// <summary>
    /// Renders a declarative validation rule without its property subject - the form used on concepts,
    /// where the concept's own value is implied.
    /// </summary>
    /// <param name="rule">The <see cref="ValidationRuleSyntax"/> to render.</param>
    /// <returns>The rendered rule text including any message.</returns>
    public static string ImpliedSubjectValidationRule(ValidationRuleSyntax rule)
    {
        var head = $"{ValidationRuleBody(rule)}{Severity(rule.Severity)}";
        return rule.Message is null ? head : $"{head} message {LocalizableString(rule.Message)}";
    }

    /// <summary>
    /// Renders a string operand that may reference a localized string - valid <c>$strings.&lt;key&gt;</c>
    /// references are emitted unquoted, everything else as a quoted string literal.
    /// </summary>
    /// <param name="value">The value to render.</param>
    /// <returns>The rendered operand text.</returns>
    public static string LocalizableString(string value) =>
        LocalizationReferenceRegex().IsMatch(value) ? value : StringLiteral.Quote(value);

    /// <summary>
    /// Renders the value of a <see cref="TagSyntax"/> to its surface form - bare for identifier-like
    /// static tags, the regular expression form otherwise.
    /// </summary>
    /// <param name="tag">The <see cref="TagSyntax"/> to render.</param>
    /// <returns>The rendered tag value text.</returns>
    public static string Tag(TagSyntax tag) =>
        tag.Value is LiteralExpressionSyntax { Value: string text } && IdentifierRegex().IsMatch(text) && text is not ("true" or "false" or "null")
            ? text
            : ExpressionCore(tag.Value);

    /// <summary>
    /// Renders an <see cref="InteractionTriggerSyntax"/> to the text that follows <c>on</c>.
    /// </summary>
    /// <param name="trigger">The <see cref="InteractionTriggerSyntax"/> to render.</param>
    /// <returns>The rendered trigger text, without the leading <c>on</c>.</returns>
    /// <exception cref="UnsupportedSyntaxForPrinting"></exception>
    public static string InteractionTrigger(InteractionTriggerSyntax trigger) => trigger switch
    {
        BuiltInInteractionTriggerSyntax builtIn => InteractionTriggerKindText(builtIn.Kind),
        EventInteractionTriggerSyntax @event => $"event {@event.EventName}",
        IntervalInteractionTriggerSyntax interval => $"interval {interval.Amount} {IntervalUnitText(interval.Amount, interval.Unit)}",
        ApplicationTriggerInteractionTriggerSyntax application => application.TriggerName,
        _ => throw Unsupported("interaction trigger", trigger)
    };

    /// <summary>
    /// Renders an <see cref="InteractionActionSyntax"/> to its single line surface form, without its arguments
    /// or continuations.
    /// </summary>
    /// <param name="action">The <see cref="InteractionActionSyntax"/> to render.</param>
    /// <returns>The rendered action text.</returns>
    /// <exception cref="UnsupportedSyntaxForPrinting"></exception>
    public static string InteractionAction(InteractionActionSyntax action) => action switch
    {
        ExecuteCommandActionSyntax execute => $"execute {execute.Command}",
        NavigateActionSyntax navigate => $"navigate to {navigate.Screen}",
        NavigateBackActionSyntax => "navigate back",
        OpenScreenDialogActionSyntax open => $"open dialog screen {open.Screen}",
        OpenDialogActionSyntax open => $"open dialog {open.DialogTemplate}",
        CloseDialogActionSyntax => "close dialog",
        RefreshQueryActionSyntax refresh => $"refresh {refresh.Query}",
        SetStateActionSyntax set => $"set {set.Target} to {set.Value}",
        NotifyActionSyntax notify => $"notify {NotificationLevelText(notify.Level)} {InteractionMessage(notify.Message, notify.MessageIsLiteral)}",
        ConfirmActionSyntax confirm => $"confirm {InteractionMessage(confirm.Message, confirm.MessageIsLiteral)}",
        RaiseTriggerActionSyntax raise => $"raise {raise.Trigger}",
        _ => throw Unsupported("interaction action", action)
    };

    /// <summary>
    /// Renders the <c>when</c> trigger of a capture <c>append</c> to its surface form.
    /// </summary>
    /// <param name="when">The <see cref="CaptureWhenSyntax"/> to render.</param>
    /// <returns>The rendered trigger text.</returns>
    /// <exception cref="UnsupportedSyntaxForPrinting"></exception>
    public static string CaptureWhen(CaptureWhenSyntax when)
    {
        var properties = when.Properties.ToList();
        return when.Kind switch
        {
            CaptureWhenKind.Added => "added",
            CaptureWhenKind.Removed => "removed",
            CaptureWhenKind.PropertyChanged => properties[0],
            CaptureWhenKind.Changed => properties.Count > 0 ? properties[0] : string.Empty,
            CaptureWhenKind.ValueTransition => $"{properties[0]} from {StringLiteral.Quote(when.FromValue ?? string.Empty)} to {StringLiteral.Quote(when.ToValue ?? string.Empty)}",
            CaptureWhenKind.LogicalOr => string.Join(" or ", properties),
            CaptureWhenKind.LogicalAnd => string.Join(" and ", properties),
            CaptureWhenKind.Expression => when.Expression ?? string.Empty,
            _ => throw new UnsupportedSyntaxForPrinting("capture trigger kind", when.Kind.ToString())
        };
    }

    /// <summary>
    /// Gets whether a value is an object or a list, printed as an indented block rather than on its line.
    /// </summary>
    /// <param name="expression">The <see cref="ExpressionSyntax"/> to check.</param>
    /// <returns>Whether the value is structured.</returns>
    internal static bool IsStructured(ExpressionSyntax expression) => expression is ObjectExpressionSyntax or ListExpressionSyntax;

    /// <summary>
    /// Renders the name of an object member as written in a structured block.
    /// </summary>
    /// <param name="name">The member name.</param>
    /// <returns>The bare identifier, <c>@item</c> for a member named <c>item</c>, or a quoted name.</returns>
    internal static string MemberName(string name)
    {
        if (name == "item") return "@item";
        return MemberIdentifierRegex().IsMatch(name) ? name : StringLiteral.Quote(name);
    }

    internal static string Expression(ExpressionSyntax expression, NumericMode mode)
    {
        SourceNumericModes.Validate(expression, mode);
        return ExpressionCore(expression);
    }

    internal static string Severity(ValidationSeverity severity) => severity switch
    {
        ValidationSeverity.Error => string.Empty,
        ValidationSeverity.Warning => " severity warning",
        ValidationSeverity.Information => " severity information",
        _ => throw new UnsupportedSyntaxForPrinting("validation severity", severity.ToString())
    };

    // 'every 1 day' rather than 'every 1 days' - a schedule is read aloud, and the plural is what the
    // language accepts on the way in, not what it insists on writing back out.
    internal static string IntervalUnitText(int amount, IntervalUnit unit)
    {
        var plural = unit switch
        {
            IntervalUnit.Seconds => "seconds",
            IntervalUnit.Minutes => "minutes",
            IntervalUnit.Hours => "hours",
            IntervalUnit.Days => "days",
            _ => throw new UnsupportedSyntaxForPrinting("interval unit", unit.ToString())
        };

        return amount == 1 ? plural[..^1] : plural;
    }

    static string ExpressionCore(ExpressionSyntax expression) => expression switch
    {
        LiteralExpressionSyntax literal => Literal(literal.Value),
        ListExpressionSyntax or ObjectExpressionSyntax => throw new UnsupportedSyntaxForPrinting("structured value on one line (objects and lists are written as indented blocks)", expression.GetType().Name),
        CaseValueExpressionSyntax value => $"case.{value.Parameter}",
        PathExpressionSyntax path => path.Path,
        ContextExpressionSyntax context => $"$context.{context.Path}",
        IdentityExpressionSyntax identity => $"$identity.{identity.Path}",
        RefusalExpressionSyntax refusal => $"$refusal.{refusal.Member}",
        InvocationValueExpressionSyntax value => value.Member.Length == 0 ? $"${value.Source}" : $"${value.Source}.{value.Member}",
        EnvironmentExpressionSyntax environment => $"$env.{environment.Name}",
        StringsExpressionSyntax strings => $"$strings.{strings.Key}",
        SourceItemExpressionSyntax sourceItem => $"$.{sourceItem.Path}",
        EventSourceIdExpressionSyntax => "$eventSourceId",
        EventContextExpressionSyntax eventContext => $"$eventContext.{eventContext.Path}",
        CausedByExpressionSyntax causedBy => causedBy.Property is null ? "$causedBy" : $"$causedBy.{causedBy.Property}",
        TemplateExpressionSyntax template => Template(template),
        ArithmeticExpressionSyntax arithmetic => $"{ExpressionCore(arithmetic.Left)} {arithmetic.Operator} {ExpressionCore(arithmetic.Right)}",
        ClockOffsetExpressionSyntax clock => $"{clock.Clock} {(clock.Amount < 0 ? "-" : "+")} {clock.AmountPath ?? Math.Abs((long)clock.Amount).ToString(CultureInfo.InvariantCulture)} {clock.Unit}",
        DateOfExpressionSyntax dateOf => $"date of {ExpressionCore(dateOf.Operand)}",
        RawExpressionSyntax raw => raw.Text,
        _ => throw Unsupported("expression", expression)
    };

    [GeneratedRegex(@"^[\p{L}_][\p{L}\p{N}_]*$", RegexOptions.NonBacktracking)]
    private static partial Regex MemberIdentifierRegex();

    static string Literal(object? value) => value switch
    {
        null => "null",
        bool boolean => boolean ? "true" : "false",
        string text => StringLiteral.Quote(text),
        ExactNumber number => number.CanonicalText,
        double number => Number(number),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    static string Number(double number) =>
        number == Math.Floor(number) && number >= long.MinValue && number < 9223372036854775808d
            ? ((long)number).ToString(CultureInfo.InvariantCulture)
            : ResponseNumber(number);

    static string Template(TemplateExpressionSyntax template)
    {
        var builder = new StringBuilder("`");
        foreach (var part in template.Parts)
        {
            builder.Append(part switch
            {
                TemplateTextSyntax text => text.Text,
                TemplateInterpolationSyntax interpolation => $"${{{ExpressionCore(interpolation.Expression)}}}",
                _ => throw Unsupported("template part", part)
            });
        }

        return builder.Append('`').ToString();
    }

    static string Comparison(ComparisonOperator @operator) => @operator switch
    {
        ComparisonOperator.Equal => "==",
        ComparisonOperator.NotEqual => "!=",
        ComparisonOperator.GreaterThan => ">",
        ComparisonOperator.GreaterThanOrEqual => ">=",
        ComparisonOperator.LessThan => "<",
        ComparisonOperator.LessThanOrEqual => "<=",
        ComparisonOperator.Contains => "contains",
        ComparisonOperator.StartsWith => "starts with",
        _ => throw new UnsupportedSyntaxForPrinting("comparison operator", @operator.ToString())
    };

    static string Logical(LogicalOperator @operator) => @operator switch
    {
        LogicalOperator.And => "and",
        LogicalOperator.Or => "or",
        _ => throw new UnsupportedSyntaxForPrinting("logical operator", @operator.ToString())
    };

    /// <summary>
    /// Renders two conditions combined with an operator, parenthesising an operand that would otherwise
    /// be read back as a different condition.
    /// </summary>
    /// <remarks>
    /// <c>and</c> binds tighter than <c>or</c> and both are left associative, so an operand needs its
    /// parentheses when it is itself a combination and either sits on the right - where left association
    /// would otherwise claim its left operand - or combines with a different operator, where precedence
    /// alone decides the grouping. The second case is only sometimes load bearing, <c>a or (b and c)</c>
    /// reads back the same without them, but a document is written to be read by someone who should not
    /// have to know the precedence table to know what it says.
    /// </remarks>
    /// <exception cref="UnsupportedSyntaxForPrinting"></exception>
    static string AvailabilityNames(AvailabilityRequirementSyntax requirement) => requirement switch
    {
        AudienceAvailabilityRequirementSyntax audience => audience.Negated ? $"not {audience.Audience}" : audience.Audience,
        AvailabilityReferenceSyntax reference => reference.Availability,
        LogicalAvailabilityRequirementSyntax logical => Combined(
            AvailabilityNames(logical.Left),
            logical.Left is LogicalAvailabilityRequirementSyntax left ? left.Operator : null,
            logical.Operator,
            AvailabilityNames(logical.Right),
            logical.Right is LogicalAvailabilityRequirementSyntax right ? right.Operator : null),
        _ => throw Unsupported("availability requirement", requirement)
    };

    static int AvailabilityLeafCount(AvailabilityRequirementSyntax requirement) => requirement switch
    {
        LogicalAvailabilityRequirementSyntax logical => AvailabilityLeafCount(logical.Left) + AvailabilityLeafCount(logical.Right),
        _ => 1
    };

    static string Combined(string left, LogicalOperator? leftOperator, LogicalOperator @operator, string right, LogicalOperator? rightOperator) =>
        $"{Group(left, leftOperator is { } nestedLeft && nestedLeft != @operator)} {Logical(@operator)} {Group(right, rightOperator is not null)}";

    static string Group(string condition, bool grouped) => grouped ? $"({condition})" : condition;

    static LogicalOperator? OperatorOf(ConditionSyntax condition) =>
        condition is LogicalConditionSyntax logical ? logical.Operator : null;

    static LogicalOperator? OperatorOf(PolicyConditionSyntax condition) =>
        condition is LogicalPolicyConditionSyntax logical ? logical.Operator : null;

    static LogicalOperator? OperatorOf(PolicyRequirementSyntax requirement) =>
        requirement is LogicalPolicyRequirementSyntax logical ? logical.Operator : null;

    /// <summary>
    /// Renders a message operand in the form it was authored - quoted when it was a literal, bare when it was a
    /// <c>$strings.</c> reference or a binding.
    /// </summary>
    /// <param name="message"></param>
    /// <param name="isLiteral"></param>
    static string InteractionMessage(string message, bool isLiteral) =>
        isLiteral ? StringLiteral.Quote(message) : message;

    static string InteractionTriggerKindText(InteractionTriggerKind kind) => kind switch
    {
        InteractionTriggerKind.Click => "click",
        InteractionTriggerKind.DoubleClick => "double click",
        InteractionTriggerKind.Select => "select",
        InteractionTriggerKind.Submit => "submit",
        InteractionTriggerKind.Change => "change",
        InteractionTriggerKind.Load => "load",
        InteractionTriggerKind.Unload => "unload",
        InteractionTriggerKind.Enter => "enter",
        InteractionTriggerKind.Leave => "leave",
        _ => throw new UnsupportedSyntaxForPrinting("interaction trigger kind", kind.ToString())
    };

    static string NotificationLevelText(NotificationLevel level) => level switch
    {
        NotificationLevel.Info => "info",
        NotificationLevel.Warning => "warning",
        NotificationLevel.Error => "error",
        _ => throw new UnsupportedSyntaxForPrinting("notification level", level.ToString())
    };

    static string Schedule(ScheduleTriggerSourceSyntax schedule)
    {
        var time = $"at {schedule.Time:HH\\:mm}";
        if (schedule.DayOfWeek is { } dayOfWeek)
        {
            return $"{time} on {dayOfWeek}";
        }

        return schedule.DayOfMonth is { } dayOfMonth ? $"{time} on day {dayOfMonth.ToString(CultureInfo.InvariantCulture)}" : time;
    }

    static string ClaimCondition(ClaimConditionSyntax claim)
    {
        if (claim.MatchesSubject)
        {
            return $"claim {StringLiteral.Quote(claim.Claim)} matches subject";
        }

        var target = claim.Matches is null ? Literal(string.Empty) : ExpressionCore(claim.Matches);
        return $"claim {StringLiteral.Quote(claim.Claim)} matches {target}";
    }

    static string ValidationRuleBody(ValidationRuleSyntax rule)
    {
        var value = rule.Value is null ? string.Empty : ExpressionCore(rule.Value);
        return rule.Rule switch
        {
            ValidationRuleKind.NotEmpty => "not empty",
            ValidationRuleKind.Max => $"max {value}",
            ValidationRuleKind.Min => $"min {value}",
            ValidationRuleKind.GreaterThan => $"> {value}",
            ValidationRuleKind.GreaterThanOrEqual => $">= {value}",
            ValidationRuleKind.LessThan => $"< {value}",
            ValidationRuleKind.LessThanOrEqual => $"<= {value}",
            ValidationRuleKind.Equal => $"== {value}",
            ValidationRuleKind.NotEqual => $"!= {value}",
            ValidationRuleKind.Length => $"length == {value}",
            ValidationRuleKind.Matches => $"matches {value}",
            ValidationRuleKind.Contains => $"contains {value}",
            ValidationRuleKind.NotContains => $"not contains {value}",
            ValidationRuleKind.StartsWith => $"starts with {value}",
            ValidationRuleKind.EndsWith => $"ends with {value}",
            ValidationRuleKind.DecimalPlaces => $"decimals <= {value}",
            ValidationRuleKind.AllGreaterThan => $"all > {value}",
            ValidationRuleKind.AllGreaterThanOrEqual => $"all >= {value}",
            ValidationRuleKind.Rule => $"rule {value}",
            ValidationRuleKind.Checksum when rule.Value is LiteralExpressionSyntax { Value: string algorithm } => $"checksum {algorithm}",
            _ => throw new UnsupportedSyntaxForPrinting("validation rule kind", rule.Rule.ToString())
        };
    }

    static UnsupportedSyntaxForPrinting Unsupported(string construct, SyntaxNode node) =>
        new(construct, node.GetType().Name);

    [GeneratedRegex(@"^[A-Za-z_]\w*$", RegexOptions.NonBacktracking)]
    private static partial Regex IdentifierRegex();

    [GeneratedRegex(@"\A\$strings\.[A-Za-z_]\w*(?:\.\w+)*\z", RegexOptions.NonBacktracking)]
    private static partial Regex LocalizationReferenceRegex();
}
