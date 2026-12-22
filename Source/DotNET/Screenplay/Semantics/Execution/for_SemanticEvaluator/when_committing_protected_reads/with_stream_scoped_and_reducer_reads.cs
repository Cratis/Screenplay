// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator.when_committing_protected_reads;

public class with_stream_scoped_and_reducer_reads : Specification
{
    readonly SemanticEvaluator _evaluator = new();
    SemanticExecutionPlan _plan;

    void Establish() => _plan = SemanticExecutionPlan.Compile(canonical_serialization_golden_vectors.CreateSemanticModelV75()).Plan!;

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, "period:")]
    [InlineData(true, "period:")]
    void should_not_read_a_value_from_another_stream_even_when_the_ordinary_row_has_it(bool selectedStreamExists, string? prefix)
    {
        if (prefix is not null)
        {
            var model = _plan.Model;
            var application = model.Application with
            {
                EventSources = [.. model.Application.EventSources.Select(source => source with
                {
                    Streams = [.. source.Streams.Select(stream => stream.StreamKind == "stored-balances" ? stream with { StreamIdPrefix = prefix } : stream)]
                })]
            };
            _plan = SemanticExecutionPlan.Compile(ExecutableSemanticModel.Create(model.LanguageVersion, model.SemanticVersion, application)).Plan!;
        }
        var world = selectedStreamExists ? Record(SemanticWorld.Empty, "A", "selected value") : SemanticWorld.Empty;
        world = Record(world, "B", "other value");
        world.ReadModels.Single().Values.ShouldContain(value => value.Value == SemanticValue.Text("other value"));
        world.Facts.Last().Route!.StreamId.ShouldEqual(prefix + "B");

        var result = _evaluator.Execute(_plan, world, Request("Approve"));
        if (selectedStreamExists)
            ((SemanticAccepted)result).Facts.Single().Values.Single().Value.ShouldEqual(SemanticValue.Text("selected value"));
        else
            ((SemanticRejected)result).Category.ShouldEqual(SemanticRejectionCategory.Validation);
    }

    [Theory]
    [InlineData("A", true)]
    [InlineData("B", false)]
    void should_conflict_only_at_the_selected_stream_and_key(string appendedStream, bool conflict)
    {
        var world = Record(SemanticWorld.Empty, "A", "selected value");
        var decision = _evaluator.Decide(_plan, world, Request("Approve"));
        var latest = Record(world, appendedStream, "new value");

        var result = decision.Commit(latest);
        if (conflict)
            ((SemanticConflict)result).Category.ShouldEqual(SemanticConflictCategory.DecisionStateChanged);
        else
            ((SemanticAccepted)result).Facts.Single().Values.Single().Value.ShouldEqual(SemanticValue.Text("selected value"));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    void should_conflict_on_a_reducer_transition_across_streams(string appendedStream)
    {
        var model = _plan.ReadModels.Values.Single(value => value.Name == "Restatement");
        var key = SemanticValue.Text("account");
        var original = new SemanticReadModelInstance(model.Id, key, [new(model.Properties.Single(property => property.Name == "value").Id, SemanticValue.Text("original"))]);
        var world = SemanticWorld.Create([], [original]);
        var decision = _evaluator.Decide(_plan, world, Request("ApproveRestatement"));
        var restated = _plan.Events.Values.Single(value => value.Name == "Restated");
        var fact = new SemanticFact(restated.Id, key, [new(restated.Properties.Single().Id, SemanticValue.Text("restated"))])
        {
            Route = new("stored-ledger", "stored-balances", appendedStream),
            Context = new(new(SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text), key))
        };
        // Append a fact committed by a host that supplies the opaque reducer body.
        var latest = SemanticWorld.Create([fact], [original]);

        var result = (SemanticConflict)decision.Commit(latest);
        result.Category.ShouldEqual(SemanticConflictCategory.DecisionStateChanged);
        result.World.ShouldBeSame(latest);
    }

    SemanticWorld Record(SemanticWorld world, string stream, string value) =>
        ((SemanticAccepted)_evaluator.Execute(_plan, world, Request("Record", stream, value))).World;

    SemanticExecutionRequest Request(string name, string stream = "A", string value = "")
    {
        var command = _plan.Commands.Values.Single(value => value.Name == name);
        var properties = command.Properties.Select(property => new SemanticPropertyValue(property.Id, SemanticValue.Text(property.Name switch
        {
            "period" => stream,
            "value" => value,
            _ => "account"
        })));
        return SemanticExecutionRequest.Create(command.Id, [.. properties], []);
    }
}
