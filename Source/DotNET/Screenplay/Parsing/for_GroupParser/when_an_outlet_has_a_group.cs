// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_GroupParser;

public class when_an_outlet_has_a_group : Specification
{
    const string Source =
        """
        module Catalog
          feature Products
            outlet toolbar overrides
              group more title "More"
                button refresh title "Refresh" runs refresh
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Parse(Source);

    [Fact] void should_parse_the_outlet_group_without_diagnostics() => _result.Diagnostics.ShouldBeEmpty();
    [Fact] void should_keep_the_outlet_group() => new ScreenplayPrinter().Print(_result.Value!).ShouldContain("      group more title \"More\"");
}
