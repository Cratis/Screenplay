// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_InteractionParser;

public class when_recovering_an_invalid_uses_header : Specification
{
    const string Source = """
        screen Home
          uses Missing extra
            target item.id
          title "Sibling"
        """;

    ParserContext _context;
    ScreenSyntax _screen;

    void Establish() => _context = new(new(SourceLineSplitter.Split(Source)));

    void Because() => _screen = ScreenParser.Parse(_context, _context.Reader.TakeSignificant());

    [Fact] void should_omit_the_invalid_attachment_and_preserve_the_title() => _screen.Directives.Single().ShouldBeOfExactType<ScreenTitleSyntax>();
    [Fact] void should_report_one_invalid_attachment() => _context.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldEqual([DiagnosticCodes.InvalidUsesDeclaration]);
}
