// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_action_presentation : Specification
{
    const string Source = """
        screen List
          action Retry for item
            presentation extension "$strings.literal text"
            presentation label $strings.key
        """;

    ApplicationSyntax _original;
    string _printed;
    CompilationResult<ApplicationSyntax> _reparsed;

    void Establish() => _original = new ScreenplayCompiler().Parse(Source).Value!;

    void Because()
    {
        _printed = new ScreenplayPrinter().Print(_original);
        _reparsed = new ScreenplayCompiler().Parse(_printed);
    }

    [Fact] void should_keep_the_literal_quoted() => _printed.ShouldContain("presentation extension \"$strings.literal text\"");
    [Fact] void should_keep_the_reference_bare() => _printed.ShouldContain("presentation label $strings.key");
    [Fact] void should_reparse_without_errors() => _reparsed.Success.ShouldBeTrue();
    [Fact] void should_preserve_the_action_presentation() => SyntaxJson.StructurallyEqual(_original, _reparsed.Value!).ShouldBeTrue();
}
