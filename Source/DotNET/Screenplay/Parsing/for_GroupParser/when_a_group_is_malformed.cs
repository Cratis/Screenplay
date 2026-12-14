// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_GroupParser;

public class when_a_group_is_malformed : Specification
{
    const string Source =
        """
        group
        group Two Names
        group Finance
          carries Auditor
          operator only
          description "Works in finance"
            unexpected
          description "Duplicate"
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_report_each_malformed_line() => _result.Diagnostics.Where(_ => _.Code == "PLAY1234").Select(_ => _.Location.Line).ShouldEqual([1, 2, 4, 5, 7, 8]);
}
