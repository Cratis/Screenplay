// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_presence_tests.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_presence_tests;

public class on_each_optional_type : Specification
{
    [Theory]
    [InlineData("String")]
    [InlineData("Int")]
    [InlineData("Bool")]
    [InlineData("Date")]
    [InlineData("DateTime")]
    [InlineData("Time")]
    [InlineData("Uuid")]
    [InlineData("NoteKind")]
    [InlineData("NoteText")]
    [InlineData("Detail")]
    [InlineData("String[]")]
    void should_select_v88_and_fill_the_required_event_property(string type)
    {
        var model = a_presence_source.Compile(a_presence_source.Create(type: type, target: type));
        model.LanguageVersion.ShouldEqual(LanguageVersion.V88);
        model.SemanticVersion.ShouldEqual(SemanticVersion.V88);
        var command = a_presence_source.Command(model);
        var produced = command.Produces.Single();
        produced.When.ShouldEqual(new SemanticComparison(new(a_presence_source.Property(command, "note"), null), SemanticComparisonOperator.NotEqual, new(default, SemanticValue.Null)));
        produced.Mappings.Length.ShouldEqual(1);
    }

    [Fact]
    void should_keep_an_earlier_version_without_a_presence_test() =>
        a_presence_source.Compile(a_presence_source.Create("status == \"sent\"", target: "String optional")).SemanticVersion.IsAtLeast(SemanticVersion.V88).ShouldBeFalse();
}
