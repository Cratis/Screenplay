// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

// Resolves the calendar zone a command or query evaluates its clock operands in (decision 0106). A zone that is required and
// missing, unknown or invalid is a failure with a message: it is never replaced by UTC or by the application zone.
internal static class SemanticCalendar
{
    internal static SemanticClockContext? Resolve(SemanticApplication application, SemanticCommand command, SemanticExecutionRequest request, out string? failure)
    {
        failure = null;
        if (request.Occurrence?.Occurred is not { } occurred)
        {
            failure = "A command using a clock operand needs the instant of the command; the execution request supplies no occurrence.";
            return null;
        }

        var id = ZoneId(application, command, request, out failure);
        if (id is null) return null;
        if (!IanaTimeZones.TryFind(id, out var zone))
        {
            failure = $"The calendar time zone '{id}' is not a known IANA time zone.";
            return null;
        }

        return new SemanticClockContext(occurred, zone);
    }

    internal static SemanticClockContext? ResolveQuery(SemanticApplication application, SemanticKeyedQuery query, SemanticCalendarContext context, out string? failure)
    {
        failure = null;
        if (context.Occurred is not { } occurred)
        {
            failure = "A query with a clock-based tone or computed field needs the execution instant.";
            return null;
        }

        var id = query.Calendar is { } calendar
            ? CalendarZoneId(calendar, $"Query '{query.Name}'", context, out failure)
            : context.ScenarioTimeZone ?? ApplicationZoneId(application, context.ConfiguredTimeZone, out failure);
        if (id is null) return null;
        if (!IanaTimeZones.TryFind(id, out var zone))
        {
            failure = $"The calendar time zone '{id}' is not a known IANA time zone.";
            return null;
        }
        return new(occurred, zone);
    }

    // 'given time zone' supplies $context.timeZone and every declared member a command or query calendar reads (decision 0132 D2).
    internal static ImmutableDictionary<string, string> Given(SemanticExecutionPlan plan, string? zone)
    {
        var members = ImmutableDictionary<string, string>.Empty.WithComparers(StringComparer.Ordinal);
        if (zone is null) return members;
        foreach (var member in plan.Commands.Values.Select(command => command.Calendar?.ContextMember)
            .Concat(plan.Queries.Values.Select(query => query.Calendar?.ContextMember)).OfType<string>())
        {
            if (member != SemanticTypedContextCatalog.CalendarContextMember) members = members.SetItem(member, zone);
        }

        return members;
    }

    static string? ZoneId(SemanticApplication application, SemanticCommand command, SemanticExecutionRequest request, out string? failure)
    {
        failure = null;
        if (command.Calendar is { } calendar)
            return CalendarZoneId(calendar, $"Command '{command.Name}'", SemanticCalendarContext.From(request), out failure);

        // The specification pins the zone at the application tier, above deployment configuration; a command calendar (above) still wins.
        return request.ScenarioTimeZone ?? ApplicationZoneId(application, request.ConfiguredTimeZone, out failure);
    }

    static string? CalendarZoneId(SemanticCommandCalendar calendar, string subject, SemanticCalendarContext context, out string? failure)
    {
        failure = null;
        if (calendar.TimeZone is { } literal) return literal;
        var member = calendar.ContextMember ?? SemanticTypedContextCatalog.CalendarContextMember;
        var supplied = member == SemanticTypedContextCatalog.CalendarContextMember ? context.ContextTimeZone : context.ContextTimeZones?.GetValueOrDefault(member);
        if (!string.IsNullOrWhiteSpace(supplied)) return supplied;
        failure = $"{subject} reads its calendar from $context.{member}, and the execution request supplies none.";
        return null;
    }

    // A configured zone is supplied (even when empty) or not (null); a supplied one is never replaced by the declared zone.
    static string? ApplicationZoneId(SemanticApplication application, string? configured, out string? failure)
    {
        failure = null;
        if (application.TimeZone is not { Configurable: true } || configured is null) return application.TimeZone?.Id ?? IanaTimeZones.Utc;
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        failure = "The configured application time zone is empty; supply an IANA time zone id or none.";
        return null;
    }
}
