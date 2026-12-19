// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Parsing.for_RoleParser;

public class when_carrying_an_operator_only_role
{
    [Theory]
    [InlineData("role Reader\n  carries Operator\nrole Operator\n  operator only", 1)]
    [InlineData("role Reader\n  carries Member\nrole Member\n  carries Operator\nrole Operator\n  operator only", 1, 3)]
    [InlineData("role Reader\n  carries Loop\nrole Loop\n  carries Reader\n  carries Operator\nrole Operator\n  operator only\n  carries Reader", 1, 3)]
    public void should_refuse_every_assignable_role_that_reaches_the_operator_role(string source, params int[] expectedLines)
    {
        var result = new ScreenplayCompiler().Compile(source);
        var refusals = result.Diagnostics.Where(diagnostic => diagnostic.Code == DiagnosticCodes.AssignableRoleCarriesOperatorOnlyRole).ToArray();
        refusals.Select(diagnostic => diagnostic.Location.Line).ShouldEqual(expectedLines);
        refusals.Select(diagnostic => diagnostic.Severity).Distinct().ShouldContainOnly(DiagnosticSeverity.Error);
        foreach (var refusal in refusals) refusal.Message.ShouldContain("'Operator'");
    }

    [Theory]
    [InlineData("role Supervisor\n  operator only\n  carries Operator\nrole Operator\n  operator only")]
    [InlineData("role Reader\n  carries Member\nrole Member")]
    public void should_allow_roles_with_compatible_assignment_rules(string source) =>
        new ScreenplayCompiler().Compile(source).Diagnostics.ShouldBeEmpty();
}
