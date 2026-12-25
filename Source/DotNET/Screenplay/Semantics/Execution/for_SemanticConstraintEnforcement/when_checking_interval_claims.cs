// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticConstraintEnforcement;

public class when_checking_interval_claims
{
    const string First = "2beffd5e-495c-4a11-9d7f-a7123cb06f2e";
    const string Second = "b4d5be68-c3bc-46fa-a131-ec4486985412";
    const string Third = "0c2f6b0e-6f0b-4d0e-9d53-6d1c3a1f7e55";
    const string Start = "2026-10-15T10:00:00.0000000+00:00";
    const string Source = """
        module Work
          feature Rooms
            slice StateChange Book
              command Book
                bookingId Uuid identifier
                startsAt DateTime
                duration Int
                resourceId String
                produces Booked
                  for bookingId
                  startsAt = startsAt
                  duration = duration
                  resourceId = resourceId
              event Booked
                startsAt DateTime
                duration Int
                resourceId String
              constraint NoDoubleBooking
                no overlap startsAt for duration minutes on Booked per resourceId
                ignore casing
        """;

    [Theory]
    [InlineData(0, Start)]
    [InlineData(-1, Start)]
    [InlineData(30, "0001-01-01T00:00:00.0000000+00:00")]
    [InlineData(int.MaxValue, "9999-12-31T23:59:59.0000000+00:00")]
    void should_refuse_invalid_lengths_and_empty_starts_without_appending(int duration, string startsAt)
    {
        var plan = Plan();
        var world = SemanticWorld.Empty;
        var result = Assert.IsType<SemanticRejected>(Book(plan, world, duration, startsAt, "north"));
        result.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        Assert.Same(world, result.World);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_refuse_an_invalid_interval_even_when_an_earlier_constraint_is_violated(bool collectRefusalDetails)
    {
        var plan = Plan(Source + "\n      constraint AUniqueResource\n        unique resourceId on Booked");
        var world = History(plan, null);
        var result = Assert.IsType<SemanticRejected>(Book(plan, world, 0, Start, "north", collectRefusalDetails));
        result.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        Assert.Same(world, result.World);
    }

    [Theory]
    [InlineData("2026-10-15T10:44:59.9999999+00:00", SemanticExecutionOutcomeKind.Rejected)]
    [InlineData("2026-10-15T10:45:00.0000000+00:00", SemanticExecutionOutcomeKind.Accepted)]
    void should_require_the_larger_buffer_between_cores_not_the_sum(string startsAt, SemanticExecutionOutcomeKind outcome)
    {
        var plan = Plan(Source + "\n        buffer before 10 minutes\n        buffer after 15 minutes");
        Book(plan, History(plan, null), 30, startsAt, "north").Kind.ShouldEqual(outcome);
    }

    [Theory]
    [InlineData("startsAt")]
    [InlineData("duration")]
    [InlineData("resourceId")]
    void should_refuse_an_incomplete_active_claim(string omitted)
    {
        var plan = Plan();
        var world = History(plan, omitted);
        var result = Assert.IsType<SemanticRejected>(Book(plan, world, 30, Start, "north"));
        result.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        Assert.Same(world, result.World);
    }

    [Theory]
    [InlineData("DateTime", "endsAt", null)]
    [InlineData("DateTime", "endsAt", "")]
    [InlineData("DateTime", "endsAt", "0001-01-01T00:00:00.0000000+00:00")]
    [InlineData("DateTime", "startsAt", "")]
    [InlineData("Date", "startsAt", null)]
    [InlineData("Date", "startsAt", "0001-01-01")]
    void should_ignore_a_recorded_claim_with_an_empty_date(string type, string empty, string? value)
    {
        var plan = Plan(UntilSource(type));
        var other = BookedUntil(plan, type, First);
        var emptied = With(BookedUntil(plan, type, Third), plan, empty, value);

        BookUntil(plan, SemanticWorld.Create([emptied], []), type).Kind.ShouldEqual(SemanticExecutionOutcomeKind.Accepted);

        // Every other claim is still checked.
        var rejected = Assert.IsType<SemanticRejected>(BookUntil(plan, SemanticWorld.Create([emptied, other], []), type));
        rejected.Category.ShouldEqual(SemanticRejectionCategory.Constraint);
    }

    [Theory]
    [InlineData(true, SemanticExecutionOutcomeKind.Accepted)]
    [InlineData(false, SemanticExecutionOutcomeKind.Rejected)]
    void should_use_only_the_newest_claim_of_a_source_when_dates_are_empty(bool emptyIsNewest, SemanticExecutionOutcomeKind outcome)
    {
        var plan = Plan(UntilSource("DateTime"));
        var booked = BookedUntil(plan, "DateTime", First);
        var emptied = With(booked, plan, "startsAt", string.Empty);
        BookUntil(plan, SemanticWorld.Create(emptyIsNewest ? [booked, emptied] : [emptied, booked], []), "DateTime").Kind.ShouldEqual(outcome);
    }

    [Theory]
    [InlineData("not a date", "2026-10-15T11:00:00.0000000+00:00")]
    [InlineData("not a date", "")]
    void should_refuse_a_recorded_claim_with_an_unreadable_date(string startsAt, string endsAt)
    {
        var plan = Plan(UntilSource("DateTime"));
        var unreadable = With(With(BookedUntil(plan, "DateTime", First), plan, "startsAt", startsAt), plan, "endsAt", endsAt);
        var result = Assert.IsType<SemanticRejected>(BookUntil(plan, SemanticWorld.Create([unreadable], []), "DateTime"));
        result.Category.ShouldEqual(SemanticRejectionCategory.Contract);
    }

    [Fact]
    void should_ignore_an_empty_start_when_the_interval_has_a_length()
    {
        var plan = Plan(Source + "\n        buffer before 10 minutes");
        var emptied = With(History(plan, null).Facts.Single(), plan, "startsAt", "0001-01-01T00:00:00.0000000+00:00");
        Book(plan, SemanticWorld.Create([emptied], []), 30, Start, "north").Kind.ShouldEqual(SemanticExecutionOutcomeKind.Accepted);
    }

    [Theory]
    [InlineData(true, SemanticExecutionOutcomeKind.Accepted)]
    [InlineData(false, SemanticExecutionOutcomeKind.Rejected)]
    void should_ignore_a_recorded_claim_with_a_zero_length_only_when_it_is_personal(bool personal, SemanticExecutionOutcomeKind outcome)
    {
        var plan = Plan(PersonalLengthSource(personal));
        var recorded = History(plan, null).Facts.Single();
        var property = plan.Events.Values.Single().Properties.Single(candidate => candidate.Name == "duration").Id;
        var emptied = recorded with { Values = [.. recorded.Values.Select(entry => entry.TargetProperty == property ? new(property, SemanticValue.Number(0)) : entry)] };
        Book(plan, SemanticWorld.Create([emptied], []), 30, Start, "north").Kind.ShouldEqual(outcome);
        Assert.IsType<SemanticRejected>(Book(plan, SemanticWorld.Empty, 0, Start, "north")).Category.ShouldEqual(SemanticRejectionCategory.Contract);
    }

    [Fact]
    void should_refuse_a_new_event_with_empty_dates()
    {
        const string Empty = "0001-01-01T00:00:00.0000000+00:00";
        var result = Assert.IsType<SemanticRejected>(BookUntil(Plan(UntilSource("DateTime")), SemanticWorld.Empty, "DateTime", Empty, Empty));
        result.Category.ShouldEqual(SemanticRejectionCategory.Contract);
    }

    [Theory]
    [InlineData("2026-10-15T12:29:59.9999999+02:00", false)]
    [InlineData("2026-10-15T12:30:00.0000000+02:00", true)]
    void should_compare_utc_instants_at_tick_precision(string startsAt, bool accepted)
    {
        var plan = Plan();
        var world = History(plan, null);
        var result = Book(plan, world, 30, startsAt, "NORTH");
        if (accepted)
        {
            result.Kind.ShouldEqual(SemanticExecutionOutcomeKind.Accepted);
            return;
        }

        var rejected = Assert.IsType<SemanticRejected>(result);
        rejected.Category.ShouldEqual(SemanticRejectionCategory.Constraint);
        rejected.Code.ShouldEqual("NoDoubleBooking");
        Assert.Same(world, rejected.World);
    }

    [Fact]
    void should_warn_when_the_resource_is_also_the_event_source()
    {
        var compilation = Compile(Source.Replace("for bookingId", "for resourceId", StringComparison.Ordinal));
        var warning = Assert.Single(compilation.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.IntervalScopeIsEventSource);
        warning.Message.ShouldContain("each booking must be its own event source; key the scope with `per resourceId`");
    }

    [Theory]
    [InlineData("resourceId, siteId", true)]
    [InlineData("siteId, resourceId", false)]
    void should_warn_only_when_every_rule_uses_the_source_at_the_same_scope_position(string movedScope, bool shouldWarn)
    {
        var compilation = Compile($$"""
            module Work
              feature Rooms
                slice StateChange Book
                  command Book
                    resourceId String identifier
                    siteId String
                    startsAt DateTime
                    produces Booked
                      resourceId = resourceId
                      siteId = siteId
                      startsAt = startsAt
                    produces Moved
                      resourceId = resourceId
                      siteId = siteId
                      startsAt = startsAt
                  event Booked
                    resourceId String
                    siteId String
                    startsAt DateTime
                  event Moved
                    resourceId String
                    siteId String
                    startsAt DateTime
                  constraint NoDoubleBooking
                    no overlap startsAt for 30 minutes on Booked per resourceId, siteId
                    no overlap startsAt for 30 minutes on Moved per {{movedScope}}
            """);
        compilation.Success.ShouldBeTrue();
        compilation.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.IntervalScopeIsEventSource).ShouldEqual(shouldWarn);
    }

    [Theory]
    [InlineData("startsAt DateTime", "startsAt String")]
    [InlineData("duration Int", "duration Decimal")]
    [InlineData("resourceId String", "resourceId String?")]
    void should_reject_invalid_interval_property_types(string before, string after) =>
        Assert.Contains(Compile(Source.Replace(before, after, StringComparison.Ordinal)).Diagnostics,
            diagnostic => diagnostic.Code == DiagnosticCodes.InvalidIntervalConstraintType);

    static CompilationResult<SemanticCompilation> Compile(string source)
    {
        const string Key = "work";
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Work"));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(Key), Key, "work.play", source);
        return new SemanticModelCompiler().Compile("Work", SemanticDocumentSet.Create([document], catalog));
    }

    static SemanticExecutionPlan Plan(string source = Source)
    {
        var compilation = query_filter_source.Compile(source);
        return SemanticExecutionPlan.Compile(compilation.Model).Plan!;
    }

    static SemanticWorld History(SemanticExecutionPlan plan, string? omitted)
    {
        var @event = plan.Events.Values.Single();
        return SemanticWorld.Create([new(@event.Id, SemanticValue.Text(First),
            Values(@event.Properties.Where(property => property.Name != omitted), 30, Start, "north", First))], []);
    }

    static string PersonalLengthSource(bool personal) =>
        $"concept Minutes : Int{(personal ? " pii" : string.Empty)}\n" + Source.Replace("duration Int", "duration Minutes", StringComparison.Ordinal);

    static string UntilSource(string type) => Source
        .Replace("startsAt DateTime", $"startsAt {type}", StringComparison.Ordinal)
        .Replace("duration Int", $"endsAt {type}", StringComparison.Ordinal)
        .Replace("duration = duration", "endsAt = endsAt", StringComparison.Ordinal)
        .Replace("for duration minutes", "until endsAt", StringComparison.Ordinal);

    static (string Start, string End) Period(string type) =>
        type == "Date" ? ("2026-10-15", "2026-10-17") : (Start, "2026-10-15T11:00:00.0000000+00:00");

    static SemanticFact BookedUntil(SemanticExecutionPlan plan, string type, string id)
    {
        var (start, end) = Period(type);
        var @event = plan.Events.Values.Single();
        return new(@event.Id, SemanticValue.Text(id), ValuesUntil(@event.Properties, start, end, id));
    }

    static SemanticFact With(SemanticFact fact, SemanticExecutionPlan plan, string name, string? value)
    {
        var property = plan.Events.Values.Single().Properties.Single(candidate => candidate.Name == name).Id;
        var replacement = value is null ? SemanticValue.Null : SemanticValue.Text(value);
        return fact with { Values = [.. fact.Values.Select(entry => entry.TargetProperty == property ? new(property, replacement) : entry)] };
    }

    static SemanticExecutionResult BookUntil(SemanticExecutionPlan plan, SemanticWorld world, string type, string? start = null, string? end = null)
    {
        var period = Period(type);
        var command = plan.Commands.Values.Single();
        return new SemanticEvaluator().Execute(plan, world, SemanticExecutionRequest.Create(
            command.Id, ValuesUntil(command.Properties, start ?? period.Start, end ?? period.End, Second), []));
    }

    static System.Collections.Immutable.ImmutableArray<SemanticPropertyValue> ValuesUntil(IEnumerable<SemanticProperty> properties, string start, string end, string id) =>
        [.. properties.Select(property => new SemanticPropertyValue(property.Id, SemanticValue.Text(property.Name switch
        {
            "startsAt" => start,
            "endsAt" => end,
            "resourceId" => "north",
            _ => id
        })))];

    static SemanticExecutionResult Book(SemanticExecutionPlan plan, SemanticWorld world, int duration, string start, string scope, bool collectRefusalDetails = false)
    {
        var command = plan.Commands.Values.Single();
        var request = SemanticExecutionRequest.Create(command.Id, Values(command.Properties, duration, start, scope, Second), []) with
        {
            CollectRefusalDetails = collectRefusalDetails
        };
        return new SemanticEvaluator().Execute(plan, world, request);
    }

    static System.Collections.Immutable.ImmutableArray<SemanticPropertyValue> Values(IEnumerable<SemanticProperty> properties, int duration, string start, string scope, string id) =>
        [.. properties.Select(property => new SemanticPropertyValue(property.Id, property.Name switch
        {
            "startsAt" => SemanticValue.Text(start),
            "duration" => SemanticValue.Number(duration),
            "resourceId" => SemanticValue.Text(scope),
            _ => SemanticValue.Text(id)
        }))];
}
