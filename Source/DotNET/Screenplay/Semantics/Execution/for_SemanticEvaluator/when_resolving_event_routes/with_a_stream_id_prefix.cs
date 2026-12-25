// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator.when_resolving_event_routes;

public class with_a_stream_id_prefix : given.event_route_models
{
    [Fact]
    void should_store_the_fixed_prefix_before_the_typed_key()
    {
        var plan = Plan(source: Prefixed("saltEpd:"));
        var result = new SemanticEvaluator().Execute(plan, SemanticWorld.Empty, Request(SemanticValue.Text("2026/27")));
        ((SemanticAccepted)result).Facts.Single().Route!.StreamId.ShouldEqual("saltEpd:2026/27");
    }

    [Fact]
    void should_reject_a_non_nfc_join_without_appending_a_fact()
    {
        var request = Request(SemanticValue.Text("\u0301x"));
        var evaluator = new SemanticEvaluator();
        var rejected = (SemanticRejected)evaluator.Execute(Plan(source: Prefixed("e")), SemanticWorld.Empty, request);
        rejected.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        rejected.Details.ShouldEqual(SemanticStreamIdFormatter.FailureMessage(StreamIdFormatFailure.NotNfc));
        rejected.World.Facts.ShouldBeEmpty();
        ((SemanticAccepted)evaluator.Execute(Plan(), SemanticWorld.Empty, request)).Facts.Single().Route!.StreamId.ShouldEqual("\u0301x");
    }

    [Theory]
    [InlineData("2026-10", true)]
    [InlineData("other", false)]
    void should_compare_specification_routes_using_keys(string key, bool passes)
    {
        var specification = Specification() with { ThenEvents = [new(Event.Id, []) { Route = Fixture(SemanticValue.Text(key)) }] };
        var run = new SemanticSpecificationRunner().Run(Plan(source: Prefixed("saltEpd:"), specifications: [specification]), specification.Id);
        run.Passed.ShouldEqual(passes);
        if (!passes) run.Failures.ShouldContainOnly(["Fact at index 0 does not match the expected event contract and values."]);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("p:\t", true)]
    [InlineData("e\u0301", true)]
    [InlineData("p:", false)]
    void should_refuse_an_invalid_semantic_prefix(string prefix, bool keyed)
    {
        var application = Plan(noCommands: true).Model.Application with
        {
            EventSources = [Source with { Streams = [Stream with { StreamIdPrefix = prefix, StreamIdType = keyed ? Text : null }] }]
        };
        var error = Catch.Exception(() => ExecutableSemanticModel.Create(LanguageVersion.V89, SemanticVersion.V89, application));
        error.ShouldBeOfExactType<InvalidSemanticContract>();
        error.Message.ShouldEqual("A stream id prefix requires a stream key and nonempty Unicode NFC text without control characters.");
    }

    [Fact]
    void should_not_export_a_model_that_cannot_preserve_its_prefix()
    {
        var application = Plan(source: Prefixed("saltEpd:")).Model.Application;
        // Bypass public creation to exercise the serializer's own version refusal.
        var model = ExecutableSemanticModel.CreateValidated(LanguageVersion.V8, SemanticVersion.V8, application);

        var error = Catch.Exception(() => SemanticModelSerializer.Serialize(model));
        error.ShouldBeOfExactType<InvalidSemanticContract>();
        error.Message.ShouldEqual("A stream id prefix requires ESM v89.");
    }

    static SemanticEventSource Prefixed(string prefix) => Source with { Streams = [Stream with { StreamIdPrefix = prefix }] };
}
