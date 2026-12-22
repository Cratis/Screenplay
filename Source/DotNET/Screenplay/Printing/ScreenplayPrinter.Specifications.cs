// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Printing;

/// <summary>
/// Printing of the specification sub-language - the Given/When/Then scenario body.
/// </summary>
public partial class ScreenplayPrinter
{
    static int AssertionLine(SyntaxNode[] siblings, int position)
    {
        // The assertion itself, then the nearest earlier siblings, then the nearest later ones.
        var order = new[] { position }
            .Concat(Enumerable.Range(0, position).Reverse())
            .Concat(Enumerable.Range(position + 1, siblings.Length - position - 1));
        return order
            .Select(index => siblings[index].Location.Line)
            .Where(line => line > 1)
            .DefaultIfEmpty(int.MaxValue)
            .First();
    }

    static string AbilityAnswerHeader(SpecificationAbilityAnswerSyntax answer) => answer.Answer switch
    {
        "answers" => $"given {answer.Ability} answers {answer.Outcome}",
        "fails" => answer.Reason is null ? $"given {answer.Ability} fails" : $"given {answer.Ability} fails {StringLiteral.Quote(answer.Reason)}",
        _ => $"given {answer.Ability} returns"
    };

    void WriteScenario(ScreenplayWriter writer, ScenarioSyntax scenario)
    {
        using var anchor = writer.Anchor(scenario);
        writer.Line($"scenario {scenario.Name}");
        using (writer.Indent())
        {
            WriteDescription(writer, scenario.Description, scenario);
            WriteSpecificationCaller(writer, scenario.Given);
            WriteSpecificationGivens(writer, scenario.Given);
            WriteSpecificationGivenInputs(writer, scenario.Given);
            foreach (var step in scenario.Steps)
            {
                WriteScenarioStep(writer, step);
            }
        }
    }

    void WriteScenarioStep(ScreenplayWriter writer, ScenarioStepSyntax step)
    {
        using var anchor = writer.Anchor(step);
        writer.Line($"step {step.Name}");
        using (writer.Indent())
        {
            WriteSpecificationCaller(writer, step.Body);
            WriteSpecificationWhenCommand(writer, step.Body.When);
            WriteSpecificationWhenDelivery(writer, step.Body);
            WriteSpecificationWhenSignals(writer, step.Body);
            WriteSpecificationOutcomes(writer, step.Body);
            WriteSpecificationAssertions(writer, step.Body);
            WriteSpecificationFollowUps(writer, step.Body);
        }
    }

    void WriteSpecification(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        using var anchor = writer.Anchor(specification);
        writer.Line($"specification {specification.Name}");
        using (writer.Indent())
        {
            WriteSpecificationPreamble(writer, specification);
            WriteSpecificationCaller(writer, specification);
            WriteSpecificationGivens(writer, specification);
            WriteSpecificationGivenInputs(writer, specification);
            WriteSpecificationWhenCommand(writer, specification.When);
            WriteSpecificationWhenDelivery(writer, specification);
            WriteSpecificationWhenSignals(writer, specification);
            WriteSpecificationOutcomes(writer, specification);
            WriteSpecificationAssertions(writer, specification);
            WriteSpecificationFollowUps(writer, specification);
        }
    }

    void WriteSpecificationPreamble(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        WriteDescription(writer, specification.Description, specification);
        WriteFile(writer, specification.File);
        foreach (var parameter in specification.Parameters) writer.Line($"parameter {parameter.Name} {ScreenplaySyntaxText.TypeRef(parameter.Type)}", parameter);
        foreach (var row in specification.Cases) WriteSpecificationBlock(writer, $"case {row.Name}", row, row.Values);
    }

    void WriteSpecificationCaller(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        if (specification.GivenCallerPersona is { } persona)
        {
            writer.Line($"given caller as {persona.Name}", persona);
        }

        if (specification.GivenCaller is { } caller)
        {
            WriteGivenCaller(writer, caller);
        }

        if (specification.GivenIdentity is { } identity)
        {
            writer.Line("given identity", identity);
            using (writer.Indent())
            {
                if (identity.Subject is { } subject) writer.DirectiveLine($"subject {StringLiteral.Quote(subject)}", identity, "subject");
                if (identity.Name is { } name) writer.DirectiveLine($"name {StringLiteral.Quote(name)}", identity, "name");
                if (identity.UserName is { } userName) writer.DirectiveLine($"userName {StringLiteral.Quote(userName)}", identity, "userName");
            }
        }
    }

    void WriteGivenCaller(ScreenplayWriter writer, SpecificationCallerSyntax caller)
    {
        writer.Line("given caller", caller);
        using (writer.Indent())
        {
            if (caller.Authenticated) writer.DirectiveLine("authenticated", caller, "authenticated");
            if (caller.Id is not null) writer.DirectiveLine($"id {StringLiteral.Quote(caller.Id)}", caller, "id");
            if (caller.UserName is not null) writer.DirectiveLine($"userName {StringLiteral.Quote(caller.UserName)}", caller, "userName");
            var roles = caller.Roles.ToList();
            for (var index = 0; index < roles.Count; index++)
            {
                writer.DirectiveLine($"role {StringLiteral.Quote(roles[index])}", caller, DirectiveLocationKeys.ForValue("role", roles, index));
            }
            foreach (var claim in caller.Claims) writer.Line($"claim {StringLiteral.Quote(claim.Type)} = {StringLiteral.Quote(claim.Value)}", claim);
        }
    }

    void WriteSpecificationGivens(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        if (specification.GivenClock is { } clock)
        {
            writer.Line($"given clock {StringLiteral.Quote(clock.Instant)}", clock);
        }

        WriteGivenTimeZone(writer, specification.GivenTimeZone);

        foreach (var failure in specification.GivenOperationFailures) writer.Line($"given operation {failure.Operation} fails", failure);
        foreach (var given in specification.Given) WriteSpecificationEvent(writer, "given", given);
        foreach (var given in specification.GivenReadModels ?? []) WriteSpecificationReadModel(writer, "given", given);
        foreach (var given in specification.GivenGraphs) WriteSpecificationGraph(writer, "given", given);
    }

    void WriteSpecificationGivenInputs(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        foreach (var capture in specification.GivenCaptures)
        {
            WriteSpecificationBlock(writer, $"given capture {capture.Capture}", capture, capture.Record);
        }

        foreach (var answer in specification.GivenAbilityAnswers)
        {
            WriteSpecificationBlock(writer, AbilityAnswerHeader(answer), answer, answer.Values);
        }

        foreach (var generated in specification.GivenGenerated)
        {
            writer.Assignment($"given generated {generated.Command}.{generated.Property}", generated.Source, generated);
        }
    }

    void WriteSpecificationWhenCommand(ScreenplayWriter writer, SpecificationCommandSyntax? when)
    {
        if (when is null) return;

        var inline = ScalarInline(when.Values, when.InlineProperty);
        writer.Line(SpecificationHeader(writer, $"when {when.CommandType}", when.Values, inline), when);
        using (writer.Indent())
        {
            WriteSpecificationEventSource(writer, when.For);
            foreach (var fixture in when.GeneratedValues)
            {
                writer.Assignment($"generated {fixture.Property}", fixture.Source, fixture, ScreenplaySyntaxText.ResponseValue);
            }

            WriteSpecificationValues(writer, when.Values.Where(value => value.Property != inline));
        }
    }

    void WriteSpecificationWhenDelivery(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        if (specification.WhenAppended is { } appended)
        {
            WriteSpecificationEvent(writer, "when append", appended);
        }

        if (specification.WhenRedelivered is { } redelivered)
        {
            writer.Line($"when redelivered {redelivered.EventType} to {redelivered.Reaction}", redelivered);
            using (writer.Indent())
            {
                WriteSpecificationEventSource(writer, redelivered.For);
                WriteSpecificationRoute(writer, redelivered.Stream, redelivered.NoStream);
                WriteSpecificationValues(writer, redelivered.Values);
            }
        }

        if (specification.WhenClock is { } tick)
        {
            writer.Line($"when clock {StringLiteral.Quote(tick.Instant)}", tick);
        }
    }

    void WriteSpecificationWhenSignals(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        if (specification.WhenTrigger is { } trigger)
        {
            WriteSpecificationBlock(writer, $"when trigger {trigger.Trigger}", trigger, trigger.Values);
        }

        if (specification.WhenCapture is { } captured)
        {
            WriteSpecificationBlock(writer, $"when capture {captured.Capture}", captured, captured.Record);
        }

        if (specification.WhenQuery is { } performed)
        {
            WriteSpecificationBlock(writer, $"when query {performed.Query}", performed, performed.Arguments);
        }
    }

    void WriteSpecificationOutcomes(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        foreach (var operation in specification.ThenOperations) WriteSpecificationBlock(writer, $"then operation {operation.Operation}", operation, operation.Values);
        foreach (var compensation in specification.ThenCompensated) writer.Line($"then compensated {compensation.Operation}", compensation);

        WriteSpecificationReturn(writer, specification.ThenReturns);

        if (specification.ThenEventsInAnyOrder) writer.DirectiveLine("then events in any order", specification, "then events in any order");
        if (specification.ThenNoEvents) writer.DirectiveLine("then no events", specification, "then no events");
    }

    void WriteSpecificationAssertions(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        if (specification.ThenAbsentReadModels.Any()) WriteSpecificationAssertionsInSourceOrder(writer, specification);
        else WriteSpecificationAssertionsByKind(writer, specification);
    }

    void WriteSpecificationAssertionsInSourceOrder(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        // Merge the authored kinds without reordering assertions inside a typed collection.
        // New nodes have no meaningful source line; anchor them to their nearest sibling.
        SyntaxNode[][] kinds =
        [
            [.. specification.ThenEvents],
            [.. specification.ThenReadModels ?? []],
            [.. specification.ThenAbsentReadModels],
            [.. specification.ThenQueries],
            [.. specification.ThenResults],
            specification.ThenNoResult is null ? [] : [specification.ThenNoResult],
            specification.ThenDenied is null ? [] : [specification.ThenDenied],
            [.. specification.ThenErrors]
        ];
        var positions = new int[kinds.Length];
        while (Enumerable.Range(0, kinds.Length).Any(kind => positions[kind] < kinds[kind].Length))
        {
            var kind = Enumerable.Range(0, kinds.Length)
                .Where(candidate => positions[candidate] < kinds[candidate].Length)
                .MinBy(candidate => AssertionLine(kinds[candidate], positions[candidate]));
            WriteSpecificationAssertion(writer, kinds[kind][positions[kind]++]);
        }
    }

    void WriteSpecificationAssertion(ScreenplayWriter writer, SyntaxNode assertion)
    {
        switch (assertion)
        {
            case SpecificationEventSyntax @event: WriteSpecificationEvent(writer, "then", @event); break;
            case SpecificationReadModelSyntax present: WriteSpecificationReadModel(writer, "then", present); break;
            case SpecificationAbsentReadModelSyntax absent: WriteSpecificationAbsentReadModel(writer, absent); break;
            case SpecificationQuerySyntax query: WriteSpecificationQuery(writer, query); break;
            default: WriteSpecificationResultAssertion(writer, assertion); break;
        }
    }

    void WriteSpecificationResultAssertion(ScreenplayWriter writer, SyntaxNode assertion)
    {
        switch (assertion)
        {
            case SpecificationQueryResultSyntax result: WriteSpecificationResult(writer, result); break;
            case SpecificationNoResultSyntax none: writer.Line("then no result", none); break;
            case SpecificationDeniedSyntax denied: writer.Line("then denied", denied); break;
            case SpecificationErrorSyntax error: WriteSpecificationError(writer, error); break;
        }
    }

    void WriteSpecificationAssertionsByKind(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        foreach (var then in specification.ThenEvents) WriteSpecificationEvent(writer, "then", then);
        foreach (var then in specification.ThenReadModels ?? []) WriteSpecificationReadModel(writer, "then", then);
        foreach (var then in specification.ThenQueries) WriteSpecificationQuery(writer, then);
        foreach (var result in specification.ThenResults) WriteSpecificationResult(writer, result);

        WriteSpecificationRefusals(writer, specification);
    }

    void WriteSpecificationRefusals(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        if (specification.ThenNoResult is { } none) writer.Line("then no result", none);

        if (specification.ThenDenied is { } denied) writer.Line("then denied", denied);

        foreach (var error in specification.ThenErrors) WriteSpecificationError(writer, error);
    }

    void WriteSpecificationFollowUps(ScreenplayWriter writer, SpecificationSyntax specification)
    {
        foreach (var then in specification.ThenGraphs) WriteSpecificationGraph(writer, "then", then);

        foreach (var invocation in specification.ThenInvocations)
        {
            WriteSpecificationBlock(writer, $"then invokes {invocation.Command}", invocation, invocation.Values);
        }
    }

    void WriteSpecificationError(ScreenplayWriter writer, SpecificationErrorSyntax error)
    {
        var message = error switch
        {
            { CaseValue: { } value } => $"then error case.{value.Parameter}",
            { Name: null } => "then error",
            _ => $"then error {StringLiteral.Quote(error.Name)}"
        };
        writer.Line(message, error);
    }

    void WriteSpecificationEvent(ScreenplayWriter writer, string keyword, SpecificationEventSyntax @event)
    {
        using var anchor = writer.Anchor(@event);
        writer.Line(SpecificationHeader(writer, $"{keyword} {@event.EventType}", @event.Values, ScalarInline(@event.Values, @event.InlineProperty)));
        using (writer.Indent())
        {
            WriteSpecificationEventSource(writer, @event.For);
            WriteSpecificationRoute(writer, @event.Stream, @event.NoStream);
            WriteTags(writer, @event.Tags);
            if (@event.NoTags is { } noTags) writer.Line("no tags", noTags);
            WriteSpecificationValues(writer, @event.Values.Where(value => value.Property != ScalarInline(@event.Values, @event.InlineProperty)));
        }
    }

    void WriteSpecificationRoute(ScreenplayWriter writer, SpecificationStreamSyntax? route, SpecificationNoStreamSyntax? noStream)
    {
        if (route is not null)
        {
            writer.Line($"stream {route.EventSource}.{route.Stream}", route);
            using (writer.Indent())
            {
                if (route.StreamId is { } streamId) writer.AssignmentLine("streamId", writer.Expression(streamId.Source), streamId);
                WriteStreamIdParts(writer, route, route.StreamIdParts);
            }
        }
        if (noStream is not null) writer.Line("no stream", noStream);
    }

    void WriteSpecificationReadModel(ScreenplayWriter writer, string keyword, SpecificationReadModelSyntax readModel)
    {
        using var anchor = writer.Anchor(readModel);
        writer.Line(SpecificationHeader(writer, $"{keyword} readmodel {readModel.Name}{(readModel.Exactly ? " exactly" : string.Empty)}", readModel.Properties, ScalarInline(readModel.Properties, readModel.InlineProperty)));
        using (writer.Indent())
        {
            WriteSpecificationValues(writer, readModel.Properties.Where(value => value.Property != ScalarInline(readModel.Properties, readModel.InlineProperty)));
        }
    }

    void WriteSpecificationAbsentReadModel(ScreenplayWriter writer, SpecificationAbsentReadModelSyntax readModel)
    {
        using var anchor = writer.Anchor(readModel);
        if (ScreenplaySyntaxText.IsStructured(readModel.Key)) writer.Structured($"then no readmodel {readModel.Name} for", readModel.Key);
        else writer.Line($"then no readmodel {readModel.Name} for {writer.Expression(readModel.Key)}");
    }

    void WriteSpecificationQuery(ScreenplayWriter writer, SpecificationQuerySyntax query)
    {
        using var anchor = writer.Anchor(query);
        writer.Line($"then query {query.Query}{(query.Exactly ? " exactly" : string.Empty)}");
        using (writer.Indent())
        {
            if (query.Arguments.Any())
            {
                writer.DirectiveLine("arguments", query, "arguments");
                using (writer.Indent())
                {
                    WriteSpecificationValues(writer, query.Arguments);
                }
            }

            foreach (var result in query.Results)
            {
                writer.Line("result", result);
                using (writer.Indent())
                {
                    WriteSpecificationValues(writer, result.Properties);
                }
            }
        }
    }

    void WriteSpecificationResult(ScreenplayWriter writer, SpecificationQueryResultSyntax result) =>
        WriteSpecificationBlock(writer, result.Exactly ? "then result exactly" : "then result", result, result.Properties);

    void WriteSpecificationBlock(ScreenplayWriter writer, string header, SyntaxNode node, IEnumerable<PropertyMappingSyntax> values)
    {
        using var anchor = writer.Anchor(node);
        writer.Line(header);
        using (writer.Indent())
        {
            WriteSpecificationValues(writer, values);
        }
    }

    void WriteSpecificationEventSource(ScreenplayWriter writer, ExpressionSyntax? eventSource)
    {
        if (eventSource is not null)
        {
            writer.Line($"for {writer.Expression(eventSource)}", eventSource);
        }
    }

    void WriteSpecificationValues(ScreenplayWriter writer, IEnumerable<PropertyMappingSyntax> values)
    {
        foreach (var value in values)
        {
            var property = ScreenplaySyntaxText.IsStructured(value.Source)
                ? ReservedWords.Escape(value.Property, ReservedWords.EventBody)
                : value.Property;
            writer.Assignment(property, value.Source, value);
        }
    }
}
