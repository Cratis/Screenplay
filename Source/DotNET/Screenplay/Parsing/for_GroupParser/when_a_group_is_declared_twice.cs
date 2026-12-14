// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_GroupParser;

public class when_a_group_is_declared_twice : Specification
{
    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile("group Finance\ngroup finance\ngroup Finance\n");

    [Fact] void should_report_only_the_exact_duplicate() => _result.Diagnostics.Single(_ => _.Code == "PLAY1235").Location.Line.ShouldEqual(3);
}
