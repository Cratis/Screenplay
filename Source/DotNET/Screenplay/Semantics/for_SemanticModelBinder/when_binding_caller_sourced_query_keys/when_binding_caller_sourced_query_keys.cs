// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_caller_sourced_query_keys;

public class when_binding_caller_sourced_query_keys : given.a_semantic_binder
{
    const string Model = """
        concept Username : String
        module Directory
          feature People
            slice StateView Profile
              readmodel ProfileRow
                reader Username key
                label String
              query MyProfile => ProfileRowRETURN
        """;

    [Theory]
    [InlineData("?", "        by reader Username from $identity.userName")]
    [InlineData("?", "        by reader Username from $context.identity.id")]
    [InlineData("[]", "        by reader Username from $identity.id")]
    void should_admit_caller_owned_by_parts(string cardinality, string lookup)
    {
        var result = Bind($"{Model.Replace("RETURN", cardinality)}\n{lookup}\n");

        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        result.Value!.Model.SemanticVersion.ShouldEqual(new SemanticVersion(83, 0));
    }

    [Fact]
    void should_admit_a_caller_owned_part_of_a_composite_lookup()
    {
        var model = Model.Replace("  label String", "  label String key", StringComparison.Ordinal).Replace("RETURN", "?", StringComparison.Ordinal);
        var result = Bind($"{model}\n        by\n          reader Username from $identity.userName\n          label String\n");

        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        result.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V83);
    }

    [Theory]
    [InlineData("$identity.claims.x")]
    [InlineData("$identity.name")]
    [InlineData("$identity.profile")]
    [InlineData("$context.tenant")]
    [InlineData("\"alice\"")]
    void should_refuse_sources_other_than_caller_id_and_user_name(string source)
    {
        var result = Bind($"{Model.Replace("RETURN", "?")}\n        by reader Username from {source}\n");

        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain("PLAY1240");
    }

    [Fact]
    void should_refuse_a_non_text_part()
    {
        var result = Bind($"{Model.Replace("RETURN", "?").Replace("Username : String", "Username : Uuid")}\n        by reader Username from $identity.id\n");

        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain("PLAY1241");
    }

    [Theory]
    [InlineData("filter reader Username from $identity.id")]
    [InlineData("scoped to identity")]
    void should_keep_other_query_sources_out_of_the_executable_model(string directive)
    {
        var result = Bind($"{Model.Replace("RETURN", "[]")}\n        {directive}\n");

        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.UnsupportedSemanticSyntax);
    }

    [Theory]
    [InlineData("        given caller\n          authenticated\n          id \"alice\"\n", "\n          arguments\n            reader = \"bob\"", DiagnosticCodes.UnknownSpecificationQueryArgument)]
    [InlineData("", "", DiagnosticCodes.MissingSpecificationCaller)]
    [InlineData("        given caller\n          authenticated\n", "", DiagnosticCodes.UnknownSpecificationQueryArgument)]
    void should_require_a_caller_fixture_instead_of_a_specification_argument(string caller, string arguments, string expected)
    {
        var result = Bind($"{Model.Replace("RETURN", "?")}\n        by reader Username from $identity.id\n      specification Reading\n{caller}        then query MyProfile{arguments}\n");

        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(expected);
    }
}
