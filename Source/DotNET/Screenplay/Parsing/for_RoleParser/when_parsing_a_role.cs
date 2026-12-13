// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RoleParser;

public class when_parsing_a_role : Specification
{
    const string Source =
        """
        role Maintainer
          description "Runs the organization's workspace"
          carries Member
          carries cratis-identity:access-administrator
          operator only

        role Member
        """;

    CompilationResult<ApplicationSyntax> _result;

    RoleSyntax Maintainer => _result.Value!.Roles.First();

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_compile_without_diagnostics() => _result.Diagnostics.ShouldBeEmpty();
    [Fact] void should_keep_every_role_in_order() => _result.Value!.Roles.Select(_ => _.Name).ShouldEqual(["Maintainer", "Member"]);
    [Fact] void should_carry_the_description() => Maintainer.Description.ShouldEqual("Runs the organization's workspace");
    [Fact] void should_carry_the_carried_roles_in_order() => Maintainer.Carries.Select(_ => _.Role).ShouldEqual(["Member", "cratis-identity:access-administrator"]);
    [Fact] void should_be_operator_only() => Maintainer.OperatorOnly.ShouldBeTrue();
    [Fact] void should_leave_a_role_without_a_body_assignable_by_anyone() => _result.Value!.Roles.Last().OperatorOnly.ShouldBeFalse();
}
