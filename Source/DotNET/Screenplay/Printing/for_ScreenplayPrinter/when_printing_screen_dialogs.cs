// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing.for_InteractionParser;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_printing_screen_dialogs : Specification
{
    ApplicationSyntax _parsed;
    ApplicationSyntax _roundTrip;
    ApplicationSyntax _reparsed;

    void Establish()
    {
        var source = "numbers exact\n\n" + when_opening_a_screen_as_a_dialog.Document.Replace("open dialog screen InvoiceDetails", "open dialog screen InvoiceDetails // row details", StringComparison.Ordinal);
        _parsed = new ScreenplayCompiler().Parse(source).Value!;
    }

    void Because()
    {
        _roundTrip = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(_parsed));
        _reparsed = new ScreenplayCompiler().Parse(new ScreenplayPrinter().Print(_roundTrip)).Value!;
    }

    [Fact] void should_keep_the_source_syntax_through_json() => SyntaxJson.StructurallyEqual(_parsed, _roundTrip).ShouldBeTrue();
    [Fact] void should_reparse_to_the_same_syntax() => SyntaxJson.StructurallyEqual(_parsed, _reparsed).ShouldBeTrue();
}
