// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_lifecycles.given;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_presence_tests.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_presence_tests;

public class where_they_are_not_admitted : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Suggestion = "to test whether 'note' was supplied";

    const string Reaction =
        """
        trigger NoteArrived
          status String
          note String optional
        module Billing
          feature Invoices
            slice Automation Notes
              reaction Importer
                when NoteArrived
                  status
                  note
                  produces NoteImported
                    for "notes"
                    status = status
                where status != ""
              event NoteImported
                status String
        """;

    [Theory]
    [InlineData("status != null")]
    [InlineData("detail.code != null")]
    [InlineData("note > null")]
    [InlineData("note contains null")]
    [InlineData("note == \"x\"")]
    [InlineData("note != null and note == \"x\"")]
    void should_refuse_other_forms_in_a_production(string condition)
    {
        ShouldRefuse(a_presence_source.Create(condition, target: "String optional"));
        a_presence_source.Compile(a_presence_source.Create(target: "String optional"));
    }

    [Theory]
    [InlineData("note != null")]
    [InlineData("note == null")]
    void should_refuse_them_in_a_requirement_without_suggesting_them(string requirement)
    {
        ShouldRefuse(a_presence_source.Create(requirement: requirement)).Message.ShouldNotContain(Suggestion);
        a_presence_source.Compile(a_presence_source.Create());
    }

    [Fact]
    void should_refuse_them_in_a_reaction()
    {
        ShouldRefuse(Changed(Reaction, "where status != \"\"", "where note != null")).Message.ShouldNotContain(Suggestion);
        a_presence_source.Compile(Reaction);
    }

    [Fact]
    void should_refuse_them_in_a_lifecycle_guard()
    {
        var source = Changed(a_lifecycle_source.Source, "        overdue   Bool\n", "        overdue   Bool\n        note      String optional\n");
        ShouldRefuse(Changed(source, "when overdue == true", "when note != null")).Message.ShouldNotContain(Suggestion);
        a_presence_source.Compile(source);
    }

    [Fact]
    void should_refuse_a_proven_property_as_the_destination()
    {
        var result = Bind(a_presence_source.Create(destination: "note"));
        result.Success.ShouldBeFalse();
        result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidSemanticBinding).ShouldBeTrue();
        a_presence_source.Compile(a_presence_source.Create());
    }

    [Fact]
    void should_suggest_them_for_an_optional_operand_in_a_production() =>
        ShouldRefuse(a_presence_source.Create("note == \"x\"", target: "String optional")).Message.ShouldContain(Suggestion);

    static string Changed(string source, string from, string to)
    {
        var changed = source.Replace(from, to, StringComparison.Ordinal);
        changed.ShouldNotEqual(source);
        return changed;
    }

    Diagnostic ShouldRefuse(string source)
    {
        var result = Bind(source);
        result.Success.ShouldBeFalse();
        return result.Diagnostics.First(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);
    }
}
