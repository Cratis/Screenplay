// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Languages;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        const string Startup = "Startup";
        const string Shutdown = "Shutdown";

        static readonly Dictionary<string, SemanticReactionTriggerKind> _builtInTriggerKinds = new(StringComparer.Ordinal)
        {
            [Startup] = SemanticReactionTriggerKind.Startup,
            [Shutdown] = SemanticReactionTriggerKind.Shutdown
        };

        static long IntervalSeconds(IntervalTriggerSourceSyntax interval)
        {
            var secondsPerUnit = interval.Unit switch
            {
                IntervalUnit.Seconds => 1L,
                IntervalUnit.Minutes => 60L,
                IntervalUnit.Hours => 3_600L,
                _ => 86_400L
            };
            return interval.Amount * secondsPerUnit;
        }

        static SemanticReactionTrigger ScheduledReaction(ScheduleTriggerSourceSyntax schedule) => new(SemanticReactionTriggerKind.Schedule)
        {
            At = (int)schedule.Time.ToTimeSpan().TotalSeconds,
            OnDayOfWeek = schedule.DayOfWeek is { } day ? (int)day : null,
            OnDayOfMonth = schedule.DayOfMonth
        };

        (SemanticReactionTrigger Trigger, SemanticExpressionRootKind Root, Dictionary<string, SemanticProperty> Values)? OccurrenceOf(
            ReactionSyntax reaction,
            ReactionTriggerSyntax trigger)
        {
            switch (trigger.Source)
            {
                case NamedTriggerSourceSyntax named:
                    return NamedReactionOccurrence(reaction, named.Name, trigger.Location);
                case IntervalTriggerSourceSyntax interval when interval.Amount > 0:
                    return (new(SemanticReactionTriggerKind.Interval) { Every = IntervalSeconds(interval) }, SemanticExpressionRootKind.Trigger, []);
                case ScheduleTriggerSourceSyntax schedule:
                    return (ScheduledReaction(schedule), SemanticExpressionRootKind.Trigger, []);
                default:
                    Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Reaction '{reaction.Name}' has a trigger the executable model cannot schedule.", trigger.Location);
                    return null;
            }
        }

        (SemanticReactionTrigger Trigger, SemanticExpressionRootKind Root, Dictionary<string, SemanticProperty> Values)? NamedReactionOccurrence(
            ReactionSyntax reaction,
            string name,
            SourceLocation location)
        {
            if (_events.TryGetValue(ShortName(name), out var @event))
            {
                return (new(SemanticReactionTriggerKind.Event) { Source = @event.Contract.Id }, SemanticExpressionRootKind.Event, @event.Properties);
            }

            if (_triggerDeclarations.TryGetValue(name, out var declared))
            {
                return (new(SemanticReactionTriggerKind.ApplicationTrigger) { Source = declared.Trigger.Id }, SemanticExpressionRootKind.Trigger, declared.Properties);
            }

            if (_builtInTriggerKinds.TryGetValue(name, out var kind))
            {
                return AdmitBuiltInTrigger(name, location)
                    ? (new(kind), SemanticExpressionRootKind.Trigger, [])
                    : null;
            }

            Error(DiagnosticCodes.InvalidSemanticBinding, $"Reaction '{reaction.Name}' is set off by '{name}', which is neither an event, a declared trigger, Startup nor Shutdown.", location);
            return null;
        }

        bool AdmitBuiltInTrigger(string name, SourceLocation location)
        {
            var registrations = syntax.RegisteredTriggers ?? ScreenplayLanguageRegistry.Default.Triggers;
            if (registrations.TryGetValue(name, out var definition) && definition.Values is { Count: 0 }) return true;

            Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Registered trigger '{name}' does not state an empty shape; ESM v6 cannot admit its host-provided values without a typed declaration.", location);
            return false;
        }
    }
}
