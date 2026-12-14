// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_GroupParser;

public class when_no_group_is_declared : Specification
{
    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile("policy Maintainers\n  require role \"Maintainer\"\n");

    [Fact] void should_keep_existing_policy_documents_valid() => _result.Diagnostics.ShouldBeEmpty();
    [Fact] void should_omit_the_empty_groups_member() => Syntax.Serialization.SyntaxJson.Serialize(_result.Value!).TryGetProperty("groups", out _).ShouldBeFalse();
}
