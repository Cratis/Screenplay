// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_toolbar_selection : Specification
{
    [Fact]
    void should_preserve_selection_and_the_inline_label()
    {
        const string Source = """
            module Catalog
              feature Browsing
                slice StateView Browse
                  screen Books
                    toolbar
                      item details dialog screen BookDetails for item label "Book details"
            """;
        var compiler = new ScreenplayCompiler();
        var syntax = compiler.Parse(Source).Value!;
        var decoded = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(syntax));
        var reparsed = compiler.Parse(new ScreenplayPrinter().Print(decoded));
        reparsed.Success.ShouldBeTrue();
        SyntaxJson.StructurallyEqual(syntax, reparsed.Value!).ShouldBeTrue();
    }
}
