// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses the interaction constructs - <c>behavior</c> declarations, the <c>on</c> bindings inside them, the
/// actions those bindings run, and the <c>uses</c> clause attaching a named behavior to something.
/// </summary>
/// <remarks>
/// An inline <c>on</c> block and a named <c>behavior</c> are the same construct: the inline form produces a
/// <see cref="BehaviorSyntax"/> with no name holding the one binding that was written. Everything downstream -
/// walker, printer, semantics - therefore sees one shape.
/// </remarks>
internal static partial class InteractionParser
{
    /// <summary>
    /// The deepest continuation nesting admitted. Continuations nest arbitrarily in principle
    /// (<c>execute -> on success -> confirm -> on success -> ...</c>), so the parser caps the depth and reports
    /// it rather than recursing until the stack gives out.
    /// </summary>
    public const int MaximumActionDepth = 16;

    /// <summary>
    /// The shortest interval a client is asked to honour, in seconds.
    /// </summary>
    public const int MinimumIntervalSeconds = 5;

    /// <summary>
    /// The built-in interaction kinds, by the surface text that names them. Reserved inside an <c>on</c> clause
    /// only - these words carry no special meaning anywhere else in the language.
    /// </summary>
    static readonly Dictionary<string, InteractionTriggerKind> _builtInTriggers = new(StringComparer.Ordinal)
    {
        ["click"] = InteractionTriggerKind.Click,
        ["double click"] = InteractionTriggerKind.DoubleClick,
        ["select"] = InteractionTriggerKind.Select,
        ["submit"] = InteractionTriggerKind.Submit,
        ["change"] = InteractionTriggerKind.Change,
        ["load"] = InteractionTriggerKind.Load,
        ["unload"] = InteractionTriggerKind.Unload,
        ["enter"] = InteractionTriggerKind.Enter,
        ["leave"] = InteractionTriggerKind.Leave
    };

    /// <summary>
    /// Gets the surface text of every built-in interaction kind.
    /// </summary>
    public static IEnumerable<string> BuiltInTriggerNames => _builtInTriggers.Keys;

    /// <summary>
    /// Whether the text names a built-in interaction kind.
    /// </summary>
    /// <param name="text">The text to check.</param>
    /// <returns>True when it does.</returns>
    public static bool IsBuiltInTriggerName(string text) => _builtInTriggers.ContainsKey(text);

    /// <summary>
    /// Whether the line opens an interaction directive - an <c>on</c> binding or a <c>uses</c> clause.
    /// </summary>
    /// <param name="line">The <see cref="SourceLine"/> to check.</param>
    /// <returns>True when it does.</returns>
    public static bool IsInteractionDirective(SourceLine line)
    {
        var first = LineText.FirstWord(line.Content);
        return string.Equals(first, "on", StringComparison.Ordinal) || string.Equals(first, "uses", StringComparison.Ordinal);
    }

    /// <summary>
    /// Parses an interaction directive - an inline <c>on</c> binding or a <c>uses</c> attachment - into
    /// whichever collection it belongs in.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The consumed <see cref="SourceLine"/> holding the directive.</param>
    /// <param name="behaviors">The inline behaviors attached so far.</param>
    /// <param name="usedBehaviors">The named behaviors attached so far.</param>
    /// <remarks>
    /// Every attachment site - layout, template, module, feature, form, screen, element - runs this, so a
    /// behavior means the same thing and reports the same diagnostics wherever it is written.
    /// </remarks>
    public static void ParseAttachment(
        ParserContext context,
        SourceLine line,
        List<BehaviorSyntax> behaviors,
        List<UsesBehaviorSyntax> usedBehaviors)
    {
        if (string.Equals(LineText.FirstWord(line.Content), "uses", StringComparison.Ordinal))
        {
            if (ParseUses(context, line) is { } uses)
            {
                usedBehaviors.Add(uses);
            }

            return;
        }

        if (ParseInlineBehavior(context, line) is { } behavior)
        {
            behaviors.Add(behavior);
        }
    }

    /// <summary>
    /// Parses a named behavior from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>behavior</c> header.</param>
    /// <returns>The parsed <see cref="BehaviorSyntax"/>.</returns>
    public static BehaviorSyntax ParseBehavior(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidBehaviorDeclaration, $"Invalid behavior declaration '{header.Content}' - expected 'behavior <Name>'", header.Location);
        }

        var name = match.Success ? match.Groups[1].Value : string.Empty;
        return new BehaviorBody(context, header, name).Parse();
    }

    /// <summary>
    /// Parses an inline <c>on</c> block into the anonymous behavior it is sugar for.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The consumed <see cref="SourceLine"/> holding the <c>on</c> clause.</param>
    /// <returns>The parsed <see cref="BehaviorSyntax"/>, or <c>null</c> when the clause was not usable.</returns>
    public static BehaviorSyntax? ParseInlineBehavior(ParserContext context, SourceLine line)
    {
        var binding = ParseBinding(context, line);
        return binding is null ? null : new(null, [], [binding], line.Location);
    }

    /// <summary>
    /// Parses a <c>uses</c> clause from its already consumed line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The consumed <see cref="SourceLine"/> holding the clause.</param>
    /// <returns>The parsed <see cref="UsesBehaviorSyntax"/>, or <c>null</c> when it was not usable.</returns>
    public static UsesBehaviorSyntax? ParseUses(ParserContext context, SourceLine line)
    {
        var match = UsesRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidUsesDeclaration, $"Invalid behavior attachment '{line.Content}' - expected 'uses <Behavior>'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var arguments = new List<BehaviorArgumentSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            var argument = BehaviorArgumentRegex().Match(child.Content);
            if (!argument.Success)
            {
                context.Error(
                    DiagnosticCodes.InvalidBehaviorArgument,
                    $"Invalid argument '{child.Content}' for behavior '{match.Groups[1].Value}' - expected '<parameter> <value>'",
                    child.Location);
                continue;
            }

            arguments.Add(new(argument.Groups[1].Value, argument.Groups[2].Value.Trim(), child.Location));
        }

        return new(match.Groups[1].Value, arguments, line.Location);
    }

    [GeneratedRegex(@"^with\s+([A-Za-z_]\w*)\s+from\s+(.+)$", RegexOptions.NonBacktracking)]
    internal static partial Regex WithRegex();

    static void ParseParameter(ParserContext context, SourceLine line, List<BehaviorParameterSyntax> parameters)
    {
        var match = ParameterRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidBehaviorParameter, $"Invalid parameter declaration '{line.Content}' - expected 'parameter <name> [<Type>]'", line.Location);
            return;
        }

        var name = match.Groups[1].Value;
        if (parameters.Exists(parameter => string.Equals(parameter.Name, name, StringComparison.Ordinal)))
        {
            context.Error(DiagnosticCodes.DuplicateBehaviorParameter, $"A parameter named '{name}' is already declared - parameter names must be unique within a behavior", line.Location);
            return;
        }

        var type = match.Groups[2].Success ? PropertyLineParser.ParseTypeRef(match.Groups[2].Value, line.Location) : null;
        parameters.Add(new(name, type, line.Location));
    }

    static int? ParseOrder(ParserContext context, SourceLine line)
    {
        var match = OrderRegex().Match(line.Content);
        if (match.Success && int.TryParse(match.Groups[1].Value, out var order))
        {
            return order;
        }

        context.Error(DiagnosticCodes.InvalidBehaviorOrder, $"Invalid order '{line.Content}' - expected 'order <number>'", line.Location);
        return null;
    }

    static InteractionBindingSyntax? ParseBinding(ParserContext context, SourceLine line)
    {
        var trigger = ParseTrigger(context, line);
        if (trigger is null)
        {
            context.SkipBlock(line.Indent);
            return null;
        }

        return new BindingBody(context, line, trigger).Parse();
    }

    static InteractionTriggerSyntax? ParseTrigger(ParserContext context, SourceLine line)
    {
        var match = OnRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(
                DiagnosticCodes.InvalidInteractionTrigger,
                $"Invalid interaction trigger '{line.Content}' - expected 'on <{string.Join('|', BuiltInTriggerNames)}|event <Event>|interval <n> <unit>|<ApplicationTrigger>>'",
                line.Location);
            return null;
        }

        var text = match.Groups[1].Value.Trim();

        if (_builtInTriggers.TryGetValue(text, out var kind))
        {
            return new BuiltInInteractionTriggerSyntax(kind, line.Location);
        }

        var @event = EventTriggerRegex().Match(text);
        if (@event.Success)
        {
            return new EventInteractionTriggerSyntax(@event.Groups[1].Value, line.Location);
        }

        var interval = IntervalTriggerRegex().Match(text);
        if (interval.Success)
        {
            return ParseInterval(context, line, interval);
        }

        if (ApplicationTriggerRegex().IsMatch(text) || (context.AcceptsSignalTriggers && SignalTriggerRegex().IsMatch(text)))
        {
            return new ApplicationTriggerInteractionTriggerSyntax(text, line.Location);
        }

        context.Error(
            DiagnosticCodes.InvalidInteractionTrigger,
            $"Invalid interaction trigger 'on {text}' - expected one of {string.Join(", ", BuiltInTriggerNames)}, 'event <Event>', 'interval <n> <unit>', or a declared application trigger name",
            line.Location);
        return null;
    }

    static IntervalInteractionTriggerSyntax? ParseInterval(ParserContext context, SourceLine line, Match interval)
    {
        if (!int.TryParse(interval.Groups[1].Value, CultureInfo.InvariantCulture, out var amount))
        {
            context.Error(
                DiagnosticCodes.InvalidInteractionTrigger,
                $"Invalid interaction trigger '{line.Content}' - interval amount must be between 0 and {int.MaxValue}",
                line.Location);
            return null;
        }

        var unit = ParseIntervalUnit(interval.Groups[2].Value);
        if (ToSeconds(amount, unit) < MinimumIntervalSeconds)
        {
            context.Warning(
                DiagnosticCodes.IntervalBelowFloor,
                $"An interval of {amount} {interval.Groups[2].Value} is below the {MinimumIntervalSeconds} second floor - a client cannot usefully honour it",
                line.Location);
        }

        return new(amount, unit, line.Location);
    }

    static InteractionActionSyntax? ParseAction(ParserContext context, SourceLine line, int depth)
    {
        if (depth > MaximumActionDepth)
        {
            context.Error(
                DiagnosticCodes.InteractionNestingTooDeep,
                $"Interaction nesting is deeper than {MaximumActionDepth} levels at '{line.Content}' - extract the inner actions into a named behavior",
                line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var action = ParseActionHeader(context, line);
        if (action is null)
        {
            context.SkipBlock(line.Indent);
            return null;
        }

        return new ActionBody(context, line, action, depth).Parse();
    }

    static InteractionActionSyntax? ParseActionHeader(ParserContext context, SourceLine line) => LineText.FirstWord(line.Content) switch
    {
        "execute" => ParseExecuteAction(context, line),
        "navigate" => ParseNavigateAction(context, line),
        "open" => ParseOpenDialogAction(context, line),
        "close" => ParseCloseDialogAction(context, line),
        "refresh" => ParseRefreshAction(context, line),
        "set" => ParseSetAction(context, line),
        "notify" => ParseNotifyAction(context, line),
        "confirm" => ParseConfirmAction(context, line),
        "raise" => ParseRaiseAction(context, line),
        _ => ReportUnknownAction(context, line)
    };

    static ExecuteCommandActionSyntax? ParseExecuteAction(ParserContext context, SourceLine line)
    {
        var match = ExecuteRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidExecuteAction, $"Invalid execute action '{line.Content}' - expected 'execute <Command>'", line.Location);
            return null;
        }

        return new ExecuteCommandActionSyntax(match.Groups[1].Value, line.Location);
    }

    static InteractionActionSyntax? ParseNavigateAction(ParserContext context, SourceLine line)
    {
        if (NavigateBackRegex().IsMatch(line.Content))
        {
            return new NavigateBackActionSyntax(line.Location);
        }

        var match = NavigateToRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidNavigateAction, $"Invalid navigate action '{line.Content}' - expected 'navigate to <Screen>' or 'navigate back'", line.Location);
            return null;
        }

        return new NavigateActionSyntax(match.Groups[1].Value, line.Location);
    }

    static InteractionActionSyntax? ParseOpenDialogAction(ParserContext context, SourceLine line)
    {
        var screen = OpenScreenDialogRegex().Match(line.Content);
        if (screen.Success) return new OpenScreenDialogActionSyntax(screen.Groups[1].Value, line.Location);

        var match = OpenDialogRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidOpenDialogAction, $"Invalid open dialog action '{line.Content}' - expected 'open dialog <DialogTemplate>' or 'open dialog screen <Screen>'", line.Location);
            return null;
        }

        return new OpenDialogActionSyntax(match.Groups[1].Value, line.Location);
    }

    static CloseDialogActionSyntax? ParseCloseDialogAction(ParserContext context, SourceLine line)
    {
        if (!CloseDialogRegex().IsMatch(line.Content))
        {
            context.Error(DiagnosticCodes.InvalidOpenDialogAction, $"Invalid close action '{line.Content}' - expected 'close dialog'", line.Location);
            return null;
        }

        return new CloseDialogActionSyntax(line.Location);
    }

    static RefreshQueryActionSyntax? ParseRefreshAction(ParserContext context, SourceLine line)
    {
        var match = RefreshRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidRefreshAction, $"Invalid refresh action '{line.Content}' - expected 'refresh <Query>'", line.Location);
            return null;
        }

        return new RefreshQueryActionSyntax(match.Groups[1].Value, line.Location);
    }

    static SetStateActionSyntax? ParseSetAction(ParserContext context, SourceLine line)
    {
        var match = SetRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSetAction, $"Invalid set action '{line.Content}' - expected 'set <target> to <value>'", line.Location);
            return null;
        }

        return new SetStateActionSyntax(match.Groups[1].Value, match.Groups[2].Value.Trim(), line.Location);
    }

    static NotifyActionSyntax? ParseNotifyAction(ParserContext context, SourceLine line)
    {
        var match = NotifyRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidNotifyAction, $"Invalid notify action '{line.Content}' - expected 'notify <info|warning|error> \"<text>\"'", line.Location);
            return null;
        }

        var level = match.Groups[1].Value switch
        {
            "info" => NotificationLevel.Info,
            "warning" => NotificationLevel.Warning,
            _ => NotificationLevel.Error
        };

        return new NotifyActionSyntax(level, MessageText(match, 2), line.Location) { MessageIsLiteral = match.Groups[2].Success };
    }

    static ConfirmActionSyntax? ParseConfirmAction(ParserContext context, SourceLine line)
    {
        var match = ConfirmRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidConfirmAction, $"Invalid confirm action '{line.Content}' - expected 'confirm \"<text>\"'", line.Location);
            return null;
        }

        return new ConfirmActionSyntax(MessageText(match, 1), line.Location) { MessageIsLiteral = match.Groups[1].Success };
    }

    static RaiseTriggerActionSyntax? ParseRaiseAction(ParserContext context, SourceLine line)
    {
        var match = RaiseRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidRaiseAction, $"Invalid raise action '{line.Content}' - expected 'raise <ApplicationTrigger>'", line.Location);
            return null;
        }

        return new RaiseTriggerActionSyntax(match.Groups[1].Value, line.Location);
    }

    static InteractionActionSyntax? ReportUnknownAction(ParserContext context, SourceLine line)
    {
        context.Error(
            DiagnosticCodes.UnknownInteractionAction,
            $"Unexpected '{line.Content}' where an action was expected - expected execute, navigate, open dialog, close dialog, refresh, set, notify, confirm or raise",
            line.Location);
        return null;
    }

    /// <summary>
    /// Whether the action has an outcome a continuation can branch on. <c>navigate</c>, <c>notify</c>,
    /// <c>set</c> and <c>close dialog</c> do not - they are effects that happen.
    /// </summary>
    /// <param name="action"></param>
    static bool CanFail(InteractionActionSyntax action) =>
        action is ExecuteCommandActionSyntax or RefreshQueryActionSyntax or ConfirmActionSyntax or OpenDialogActionSyntax or RaiseTriggerActionSyntax;

    static string ActionText(InteractionActionSyntax action) => action switch
    {
        ExecuteCommandActionSyntax execute => $"'execute {execute.Command}'",
        NavigateActionSyntax navigate => $"'navigate to {navigate.Screen}'",
        NavigateBackActionSyntax => "'navigate back'",
        OpenScreenDialogActionSyntax open => $"'open dialog screen {open.Screen}'",
        OpenDialogActionSyntax open => $"'open dialog {open.DialogTemplate}'",
        CloseDialogActionSyntax => "'close dialog'",
        RefreshQueryActionSyntax refresh => $"'refresh {refresh.Query}'",
        SetStateActionSyntax set => $"'set {set.Target}'",
        NotifyActionSyntax => "'notify'",
        ConfirmActionSyntax => "'confirm'",
        RaiseTriggerActionSyntax raise => $"'raise {raise.Trigger}'",
        _ => "the action"
    };

    static IntervalUnit ParseIntervalUnit(string text) => text switch
    {
        "second" or "seconds" => IntervalUnit.Seconds,
        "minute" or "minutes" => IntervalUnit.Minutes,
        "hour" or "hours" => IntervalUnit.Hours,
        _ => IntervalUnit.Days
    };

    static int ToSeconds(int amount, IntervalUnit unit) => unit switch
    {
        IntervalUnit.Seconds => amount,
        IntervalUnit.Minutes => amount * 60,
        IntervalUnit.Hours => amount * 3600,
        _ => amount * 86400
    };

    /// <summary>
    /// Reads a message operand in any of the three forms it is accepted in: a quoted literal, a
    /// <c>$strings.</c> reference, or a binding the surrounding scope supplies - a behavior's parameter, or a
    /// value from the interaction's context.
    /// </summary>
    /// <param name="match"></param>
    /// <param name="quotedGroup"></param>
    static string MessageText(Match match, int quotedGroup)
    {
        if (match.Groups[quotedGroup].Success)
        {
            return StringLiteral.Unescape(match.Groups[quotedGroup].Value);
        }

        return match.Groups[quotedGroup + 1].Success
            ? match.Groups[quotedGroup + 1].Value
            : match.Groups[quotedGroup + 2].Value;
    }

    [GeneratedRegex(@"^behavior\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^parameter\s+([A-Za-z_]\w*)(?:\s+([\w.]+(?:\[\])?))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ParameterRegex();

    [GeneratedRegex(@"^order\s+(-?\d+)$", RegexOptions.NonBacktracking)]
    private static partial Regex OrderRegex();

    [GeneratedRegex(@"^on\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex OnRegex();

    [GeneratedRegex(@"^where\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex WhereRegex();

    [GeneratedRegex(@"^event\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex EventTriggerRegex();

    [GeneratedRegex(@"^interval\s+(\d+)\s+(seconds?|minutes?|hours?|days?)$", RegexOptions.NonBacktracking)]
    private static partial Regex IntervalTriggerRegex();

    [GeneratedRegex(@"^[A-Z]\w*(\.[A-Z]\w*)?$", RegexOptions.NonBacktracking)]
    private static partial Regex ApplicationTriggerRegex();

    [GeneratedRegex(@"^[a-z]\w*$", RegexOptions.NonBacktracking)]
    private static partial Regex SignalTriggerRegex();

    [GeneratedRegex(@"^on\s+(success|failure|result)$", RegexOptions.NonBacktracking)]
    private static partial Regex ContinuationRegex();

    [GeneratedRegex(@"^execute\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ExecuteRegex();

    [GeneratedRegex(@"^navigate\s+to\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex NavigateToRegex();

    [GeneratedRegex(@"^navigate\s+back$", RegexOptions.NonBacktracking)]
    private static partial Regex NavigateBackRegex();

    [GeneratedRegex(@"^open\s+dialog\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex OpenDialogRegex();

    [GeneratedRegex(@"^open\s+dialog\s+screen\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex OpenScreenDialogRegex();

    [GeneratedRegex(@"^close\s+dialog$", RegexOptions.NonBacktracking)]
    private static partial Regex CloseDialogRegex();

    [GeneratedRegex(@"^refresh\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex RefreshRegex();

    [GeneratedRegex(@"^set\s+([\w.]+)\s+to\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex SetRegex();

    [GeneratedRegex("^notify\\s+(info|warning|error)\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*)|([A-Za-z_][\\w.]*))$", RegexOptions.NonBacktracking)]
    private static partial Regex NotifyRegex();

    [GeneratedRegex("^confirm\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*)|([A-Za-z_][\\w.]*))$", RegexOptions.NonBacktracking)]
    private static partial Regex ConfirmRegex();

    [GeneratedRegex(@"^raise\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex RaiseRegex();

    [GeneratedRegex(@"^uses\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex UsesRegex();

    [GeneratedRegex(@"^([A-Za-z_]\w*)\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex BehaviorArgumentRegex();

    sealed class ActionBody(ParserContext context, SourceLine header, InteractionActionSyntax action, int depth)
    {
        readonly List<InteractionArgumentSyntax> _arguments = [];
        readonly List<InteractionActionSyntax> _onSuccess = [];
        readonly List<InteractionActionSyntax> _onFailure = [];
        readonly List<InteractionActionSyntax> _onResult = [];
        readonly Dictionary<string, SourceLocation> _directiveLocations = [];

        /// <summary>
        /// Parses the arguments and continuations following the action header.
        /// </summary>
        /// <returns>The action with its parsed directives.</returns>
        public InteractionActionSyntax Parse()
        {
            while (context.TryPeekChild(header.Indent, out var child))
            {
                context.Reader.TakeSignificant();
                ParseDirective(child);
            }

            return action with
            {
                Arguments = _arguments,
                OnSuccess = _onSuccess,
                OnFailure = _onFailure,
                OnResult = _onResult,
                DirectiveLocations = _directiveLocations
            };
        }

        void ParseDirective(SourceLine child)
        {
            if (ParseArgument(child)) return;
            var continuation = ContinuationRegex().Match(child.Content);
            if (continuation.Success)
            {
                ParseContinuation(child, continuation.Groups[1].Value);
                return;
            }

            context.Error(
                DiagnosticCodes.UnknownInteractionAction,
                $"Unexpected '{child.Content}' in '{header.Content}' - expected 'with <name> from <binding>', 'on success', 'on failure' or 'on result'",
                child.Location);
            context.SkipBlock(child.Indent);
        }

        bool ParseArgument(SourceLine child)
        {
            var with = WithRegex().Match(child.Content);
            if (with.Success)
            {
                _arguments.Add(new(with.Groups[1].Value, with.Groups[2].Value.Trim(), child.Location));
                return true;
            }

            if (LineText.FirstWord(child.Content) != "with") return false;
            context.Error(DiagnosticCodes.InvalidInteractionArgument, $"Invalid argument '{child.Content}' - expected 'with <name> from <binding>'", child.Location);
            return true;
        }

        void ParseContinuation(SourceLine line, string keyword)
        {
            if (!ValidateContinuation(line, keyword))
            {
                context.SkipBlock(line.Indent);
                return;
            }

            var target = keyword switch
            {
                "success" => _onSuccess,
                "failure" => _onFailure,
                _ => _onResult
            };
            while (context.TryPeekChild(line.Indent, out var child))
            {
                context.Reader.TakeSignificant();
                if (ParseAction(context, child, depth + 1) is { } continuation)
                {
                    target.Add(continuation);
                }
            }

            RecordContinuationLocation(line, keyword);
        }

        // Attaching a continuation to an action without the corresponding outcome is reported rather than accepted.
        bool ValidateContinuation(SourceLine line, string keyword)
        {
            if (keyword == "result")
            {
                if (action is OpenDialogActionSyntax) return true;
                if (action is OpenScreenDialogActionSyntax)
                {
                    context.Error(DiagnosticCodes.DialogScreenReturnsPayload, $"'on result' is not valid on {ActionText(action)} - a screen opened as a dialog returns nothing", line.Location);
                    return false;
                }

                context.Error(
                    DiagnosticCodes.ResultContinuationOnNonDialogAction,
                    $"'on result' is only valid on 'open dialog' - {ActionText(action)} produces no result",
                    line.Location);
                return false;
            }

            if (CanFail(action)) return true;
            context.Error(
                DiagnosticCodes.ContinuationOnNonFailableAction,
                $"'on {keyword}' is not valid on {ActionText(action)} - it has no outcome to branch on, so the continuation could never run",
                line.Location);
            return false;
        }

        void RecordContinuationLocation(SourceLine line, string keyword)
        {
            var key = $"on {keyword}";
            if (_directiveLocations.TryGetValue(key, out var previousContinuation))
            {
                _directiveLocations[$"omitted:{key}:{previousContinuation.Line}"] = previousContinuation;
            }

            _directiveLocations[key] = line.Location;
        }
    }
}
