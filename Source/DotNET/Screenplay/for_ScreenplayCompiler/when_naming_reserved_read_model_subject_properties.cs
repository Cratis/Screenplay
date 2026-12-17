// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_naming_reserved_read_model_subject_properties : given.a_compiler
{
    const string Prefix = "module M\n  feature F\n    slice StateView S\n      readmodel R\n";

    [Theory]
    [InlineData("_subject")]
    [InlineData("__subject")]
    [InlineData("__subjects")]
    void should_report_the_reserved_name_at_the_property(string name)
    {
        var result = _compiler.Compile(Prefix + $"        {name} String");
        result.Success.ShouldBeFalse();
        var diagnostic = result.Diagnostics.Single();
        diagnostic.Code.ShouldEqual(DiagnosticCodes.ReservedReadModelSubjectProperty);
        diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Error);
        diagnostic.Message.ShouldEqual($"Read model 'R' declares '{name}', which Chronicle reserves for compliance-subject tracking (CHR0035); rename the property.");
        diagnostic.Location.Line.ShouldEqual(5);
        diagnostic.Location.Column.ShouldEqual(9);
    }

    [Fact]
    void should_report_a_reserved_name_in_a_reachable_composite_even_with_a_cycle()
    {
        var result = _compiler.Compile(Prefix + """
                    children Child[]
            type Child
              details Details
            type Details
              parent Child optional
              __subjects String
            type Unused
              _subject String
            """);
        result.Success.ShouldBeFalse();
        var diagnostic = result.Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.ReservedReadModelSubjectProperty);
        diagnostic.Location.Line.ShouldEqual(10);
        diagnostic.Location.Column.ShouldEqual(3);
    }

    [Theory]
    [InlineData("subject")]
    [InlineData("_Subject")]
    [InlineData("__Subject")]
    [InlineData("___subject")]
    [InlineData("subjects")]
    void should_accept_other_names_ordinally(string name)
    {
        var result = _compiler.Compile(Prefix + $"        {name} String");
        result.Success.ShouldBeTrue();
        result.Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    void should_leave_event_and_command_properties_alone()
    {
        var result = _compiler.Compile("module M\n  feature F\n    slice StateChange S\n      event Changed\n        _subject String\n      command Change\n        _subject String");
        result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.ReservedReadModelSubjectProperty).ShouldBeFalse();
    }
}
