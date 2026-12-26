// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler.when_compiling_anonymous_policies;

public class and_a_graph_query_is_gated : given.a_compiler
{
    [Theory]
    [InlineData("", "", "Anyone or Staff", DiagnosticCodes.AnonymousPolicyInCompositeGate)]
    [InlineData("Staff", "", "Anyone", DiagnosticCodes.AnonymousPolicyUnderEnclosingGate)]
    [InlineData("", "Anyone", "Staff", DiagnosticCodes.AnonymousPolicyUnderEnclosingGate)]
    void should_refuse_an_anonymous_policy_beside_another_gate(string module, string feature, string query, string expected) =>
        AnonymousDiagnostics(module, feature, query).ShouldContainOnly([expected]);

    [Theory]
    [InlineData("", "", "Anyone")]
    [InlineData("Anyone", "", "")]
    [InlineData("Staff", "", "Staff")]
    void should_admit_an_anonymous_policy_alone_and_other_gates_together(string module, string feature, string query) =>
        AnonymousDiagnostics(module, feature, query).ShouldBeEmpty();

    IEnumerable<string> AnonymousDiagnostics(string module, string feature, string query) =>
        _compiler.Compile(
            "concept PersonId : Uuid\nconcept GroupId : Uuid\n" +
            "policy Anyone\n  require anonymous\npolicy Staff\n  require role \"Staff\"\n" +
            $"module M\n{Authorize(2, module)}  feature F\n{Authorize(4, feature)}    slice StateView S\n" +
            "      graph G\n        node Person\n          personId PersonId key\n        node Group\n          groupId GroupId key\n" +
            "        edge MEMBER_OF source Person target Group\n" +
            "      readmodel Membership\n        personId PersonId key\n" +
            $"      query Members => Membership[] graph G\n{Authorize(8, query)}        match person:Person -MEMBER_OF-> group:Group\n        return\n          personId = person.personId\n")
        .Diagnostics
        .Select(diagnostic => diagnostic.Code)
        .Where(code => code is DiagnosticCodes.AnonymousPolicyInCompositeGate or DiagnosticCodes.AnonymousPolicyUnderEnclosingGate);

    static string Authorize(int indent, string policy) => policy.Length == 0 ? "" : $"{new string(' ', indent)}authorize {policy}\n";
}
