// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_presence_tests.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator;

public class when_testing_whether_optional_input_was_supplied : Specification
{
    // A null value is what a caller that omits the property leaves in the complete request.
    public static TheoryData<string, SemanticValue, bool> Inputs => new()
    {
        { "String", SemanticValue.Text("call back"), true },
        { "String", SemanticValue.Text(string.Empty), true },
        { "String", SemanticValue.Null, false },
        { "String[]", SemanticValue.Array([SemanticValue.Text("a")]), true },
        { "String[]", SemanticValue.Array([]), true },
        { "String[]", SemanticValue.Null, false },
        { "Bool", SemanticValue.Boolean(false), true },
        { "Int", SemanticValue.Number(0), true },
        { "Date", SemanticValue.Text("2026-01-01"), true },
        { "Date", SemanticValue.Null, false },
        { "Uuid", SemanticValue.Text("00000000-0000-0000-0000-000000000001"), true },
        { "Uuid", SemanticValue.Null, false }
    };

    [Theory]
    [MemberData(nameof(Inputs))]
    void should_record_the_event_only_for_supplied_input(string type, SemanticValue note, bool supplied)
    {
        var facts = Execute(a_presence_source.Create(type: type, target: type), note);
        facts.Length.ShouldEqual(supplied ? 1 : 0);
        if (supplied) facts[0].Values.Single().Value.ShouldEqual(note);
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    void should_record_the_event_only_for_omitted_input(string type, SemanticValue note, bool supplied) =>
        Execute(a_presence_source.Create("note == null", type, $"{type} optional"), note).Length.ShouldEqual(supplied ? 0 : 1);

    static ImmutableArray<SemanticFact> Execute(string source, SemanticValue note)
    {
        var plan = SemanticExecutionPlan.Compile(a_presence_source.Compile(source)).Plan!;
        var command = plan.Commands.Values.Single();
        var values = command.Properties.Select(property => new SemanticPropertyValue(property.Id, property.Name switch
        {
            "id" => SemanticValue.Text("INV-1"),
            "status" => SemanticValue.Text("sent"),
            "note" => note,
            _ => SemanticValue.Null
        }));
        var result = new SemanticEvaluator().Execute(plan, SemanticWorld.Empty, SemanticExecutionRequest.Create(command.Id, [.. values], []));
        return Assert.IsType<SemanticAccepted>(result).Facts;
    }
}
