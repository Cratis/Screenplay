// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_PolicyParser;

public class when_parsing_a_group_condition : Specification
{
    const string Source =
        """
        policy Finance
          require group "Finance"
        policy Auditors
          require group "Finance" or role "Auditor"
        policy OtherStaff
          require not group "Finance"
        policy Missing
          require group Finance
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Parse(Source);

    [Fact] void should_report_the_unquoted_group_name() => _result.Diagnostics.Single(_ => _.Code == "PLAY1233").Location.Line.ShouldEqual(8);
    [Fact]
    void should_parse_group_atoms_with_other_policy_conditions() => _result.Value!.Policies.Take(3).Select(_ => _.Condition!.GetType().Name)
        .ShouldEqual(["GroupConditionSyntax", "LogicalPolicyConditionSyntax", "NotPolicyConditionSyntax"]);
}
