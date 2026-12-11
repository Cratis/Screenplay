// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticConstraintEnforcement;

public class when_checking_interval_claims
{
    const string First = "2beffd5e-495c-4a11-9d7f-a7123cb06f2e";
    const string Second = "b4d5be68-c3bc-46fa-a131-ec4486985412";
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
    [InlineData(int.MaxValue, "9999-12-31T23:59:59.0000000+00:00")]
    void should_refuse_invalid_lengths_without_appending(int duration, string startsAt)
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
