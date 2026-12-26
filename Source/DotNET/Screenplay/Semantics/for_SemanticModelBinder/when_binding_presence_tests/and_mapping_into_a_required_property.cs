// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_presence_tests.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_presence_tests;

public class and_mapping_into_a_required_property : for_SemanticModelBinder.given.a_semantic_binder
{
    const string UntestedProduction = "\n        produces NoteAdded\n          for id\n          note = note\n      event NoteAdded";

    [Theory]
    [InlineData("note != null")]
    [InlineData("note != null and status == \"sent\"")]
    [InlineData("status == \"sent\" and note != null")]
    [InlineData("other == null and note != null")]
    void should_admit_a_property_the_condition_proves(string condition) =>
        a_presence_source.Compile(a_presence_source.Create(condition)).SemanticVersion.ShouldEqual(SemanticVersion.V88);

    [Theory]
    [InlineData("note == null")]
    [InlineData("other != null")]
    [InlineData("status == \"sent\"")]
    [InlineData("note != null or status == \"sent\"")]
    [InlineData("note != null or note != null")]
    void should_refuse_a_property_the_condition_does_not_prove(string condition)
    {
        ShouldRefuseTheMapping(a_presence_source.Create(condition));

        // The same condition binds when the event property is optional, so only the missing proof refuses it.
        a_presence_source.Compile(a_presence_source.Create(condition, target: "String optional"));
    }

    [Fact]
    void should_not_carry_the_proof_to_another_production()
    {
        ShouldRefuseTheMapping(WithAnUntestedProduction("String"));
        a_presence_source.Compile(WithAnUntestedProduction("String optional"));
    }

    [Fact]
    void should_keep_the_type_rules_of_the_mapping()
    {
        ShouldRefuse(a_presence_source.Create(type: "Int", target: "String"));
        a_presence_source.Compile(a_presence_source.Create(type: "Int", target: "Int"));
    }

    static string WithAnUntestedProduction(string target)
    {
        var source = a_presence_source.Create(target: target);
        var changed = source.Replace("\n      event NoteAdded", UntestedProduction, StringComparison.Ordinal);
        changed.ShouldNotEqual(source);
        return changed;
    }

    void ShouldRefuseTheMapping(string source) => ShouldRefuse(source).Message.ShouldContain("produces when note != null");

    Diagnostic ShouldRefuse(string source)
    {
        var result = Bind(source);
        result.Success.ShouldBeFalse();
        return result.Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidSemanticBinding);
    }
}
